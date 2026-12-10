using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Collections.Generic;
using System.Security.Cryptography;
using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using WF = System.Windows.Forms;
using WFAS.ToolsRegistry;
namespace PBCord.Loader {
 public sealed class App : IExternalApplication {
  static readonly ToolRegistry Registry = ToolsRegistryCatalog.Create();
  public Result OnStartup(UIControlledApplication app) {
   try { app.CreateRibbonTab("PBCord"); } catch (Autodesk.Revit.Exceptions.ArgumentException) { }
   var p = app.CreateRibbonPanel("PBCord", "Проверки");
   Add(p,"PB_Low","Проверка занижения\nвысот ПЧ",typeof(Low)); Add(p,"PB_Ceil","Проверка ВИС в\nзапотолочном пространстве",typeof(Ceil));
   var edit=app.CreateRibbonPanel("PBCord", "Результаты");
   Add(edit,"PB_Edit","Редактирование\nрезультатов",typeof(Edit));
   var d=app.CreateRibbonPanel("PBCord","Сервис"); Add(d,"PB_Update","Обновить",typeof(PublicUpdateCommand)); if(!WFAS.Update.Revit.VersionedPort.Active){ Add(d,"PB_Back","Откат\nядра",typeof(Back)); Add(d,"PB_Info","Версия\nядра",typeof(Info)); }
   app.Idling += OnIdle;
   return Result.Succeeded;
  }
  static void OnIdle(object sender, Autodesk.Revit.UI.Events.IdlingEventArgs e) { var ui=sender as UIApplication; if(WFAS.Update.Revit.VersionedPort.Active) WFAS.Update.Revit.VersionedPort.OnIdle(sender,e); else if(ui!=null) Core.Poll(ui); }
  static void Add(RibbonPanel p,string id,string title,Type t) { if(!Registry.IsVisible(id,ToolMode.Work))return; var b=p.AddItem(new PushButtonData(id,title,typeof(App).Assembly.Location,t.FullName)) as PushButton; if(b==null)return; try { bool dark=UIThemeManager.CurrentTheme==UITheme.Dark; b.ToolTip=id=="PB_Edit" ? "Удалить выбранные заливки и подписи PBCord без повторного расчёта" : title.Replace("\n"," "); string key=id=="PB_Low"?"lowheight":id=="PB_Ceil"?"ceiling":id=="PB_Edit"?"rename":id=="PB_Update"?"update":id=="PB_Back"?"rollback":"about"; b.Image=WFAS.UI.FluentRibbonIcons.Get(key+"16.png",dark); b.LargeImage=WFAS.UI.FluentRibbonIcons.Get(key+"32.png",dark); } catch(Exception ex) { System.Diagnostics.Debug.WriteLine(ex); } }
  static System.Windows.Media.Imaging.BitmapImage Icon(string id,int size,bool dark) { var a=typeof(App).Assembly; var suffix="."+id+size+(dark?"_d":"")+".png"; var n=a.GetManifestResourceNames().First(x=>x.EndsWith(suffix,StringComparison.Ordinal)); using(var stream=a.GetManifestResourceStream(n)) { var b=new System.Windows.Media.Imaging.BitmapImage(); b.BeginInit(); b.CacheOption=System.Windows.Media.Imaging.BitmapCacheOption.OnLoad; b.StreamSource=stream; b.EndInit(); b.Freeze(); return b; } }
  public Result OnShutdown(UIControlledApplication app) { app.Idling -= OnIdle; WFAS.Update.Revit.VersionedPort.Shutdown(); return Result.Succeeded; }
 }
 internal static class Core {
  static readonly string[] Names={"PBCord.ClearHeightCommand","PBCord.LowHeightCommand","PBCord.AbCeilingCommand"};
  sealed class Entry { public Assembly A; public string Hash; public string Path; public byte[] Bytes; public string ApprovalId,ApprovalChannel,PackageHash;
#if !REVIT2024
   public WFAS.HotUpdate.HotContractPeGate.Evidence Pe;
#endif
  }
  static readonly List<Entry> Loaded=new List<Entry>();
  static readonly Stack<Entry> History=new Stack<Entry>();
  static Entry active; static bool busy;
  static bool recoveryPending;
#if REVIT2024
  static readonly WFAS.HotUpdate.MetadataWorkerLoaderGate WorkerGate=new WFAS.HotUpdate.MetadataWorkerLoaderGate();
#endif
  static bool trial;
  const int Limit=12;
  const long RetainedByteLimit=128L*1024*1024;
  static string activeRequestId;
  sealed class RestartRequiredException:InvalidOperationException {public RestartRequiredException(string message):base(message){}}
  static string Meta(Assembly a,string key) => a.GetCustomAttributes<AssemblyMetadataAttribute>().FirstOrDefault(x=>x.Key==key)?.Value;
  static string Version(Entry e) => e.A.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? e.A.GetName().Version.ToString();
   static bool HashHex(string value)=>value!=null&&value.Length==64&&value.All(Uri.IsHexDigit);
   static byte[] ReadCoreBytes(string path) {
    string full=Path.GetFullPath(path);
    for(string p=full;!string.IsNullOrEmpty(p);p=Path.GetDirectoryName(p))
     if(File.Exists(p)||Directory.Exists(p))
      if((File.GetAttributes(p)&FileAttributes.ReparsePoint)!=0)throw new InvalidDataException("Reparse point is not allowed.");
    using(var input=new FileStream(full,FileMode.Open,FileAccess.Read,FileShare.Read)){
     if(input.Length<=0||input.Length>64L*1024*1024)throw new InvalidDataException("Invalid core size.");
     var bytes=new byte[(int)input.Length];int offset=0;
     while(offset<bytes.Length){int n=input.Read(bytes,offset,bytes.Length-offset);if(n==0)throw new EndOfStreamException();offset+=n;}
     if(input.ReadByte()!=-1)throw new IOException("Core changed while reading.");
     return bytes;
    }
   }
   static Entry ReadSimple(string path,string year,string expectedHash,string requestId,string channel,string packageHash,
      byte[] baseline,Version baselineVersion,Version candidateVersion) {
    if(channel!="main"||!HashHex(packageHash)||baseline==null||baselineVersion==null||candidateVersion==null)
     throw new RestartRequiredException("Incomplete WFAS-SIMPLE request context.");
    byte[] candidate=ReadCoreBytes(path);
    var approval=WFAS.HotUpdate.SimpleApprovalStore.Read(UpdateRoot(year),requestId);
    approval.Require("PBCord",year,channel,requestId,packageHash,"upgrade",baselineVersion,candidateVersion,
      ReadCoreBytes(typeof(App).Assembly.Location),baseline,candidate);
    var entry=Read(path,year,expectedHash,baselineVersion,true);
    entry.ApprovalId=requestId;entry.ApprovalChannel=channel;entry.PackageHash=packageHash;
    return entry;
   }
  static void Log(string s) { try { var dir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"PBCord"); Directory.CreateDirectory(dir); File.AppendAllText(Path.Combine(dir,"loader.log"),DateTime.Now.ToString("s")+" "+s+Environment.NewLine); } catch {} }
  static bool Unified(Assembly a,string year)=>WFAS.HotUpdate.HotContractRuntimeGate.MatchesAssembly(a,"PBCord",year);
  static bool RunningContract(string year)=>Unified(typeof(App).Assembly,year)&&(active==null||Unified(active.A,year));
  static void ValidateLoaded(Assembly a,string year,string hash,string expectedHash,Version minimumExclusive) {
   if(!RunningContract(year)||!Unified(a,year)||
      (active!=null&&!WFAS.HotUpdate.HotContractRuntimeGate.SameDirectReferences(active.A,a)))
    throw new RestartRequiredException("Несовместимый контракт ядра или прямые ссылки на сборки. Требуется полная установка.");
   var decision=WFAS.HotUpdate.UpdatePolicy.Evaluate(a.GetName().Name=="PBCord" && Meta(a,"RevitVersion")==year,expectedHash==null||hash==expectedHash,minimumExclusive==null||a.GetName().Version>minimumExclusive,Meta(a,"PBCordHotContract")=="2",true,true,true);
   if(decision!=WFAS.HotUpdate.UpdateDecision.Eligible) throw new InvalidOperationException("Несовместимое ядро или версия Revit.");
   foreach(var n in Names.Concat(new[]{"PBCord.LowHeightEditCommand"})) { var t=a.GetType(n,true); if(t.IsAbstract || !typeof(IExternalCommand).IsAssignableFrom(t) || t.GetConstructor(Type.EmptyTypes)==null) throw new InvalidOperationException(n); }
  }
  // Candidate evidence only; never turn a signed bundle into a bare legacy
  // DLL pointer. A future public queue must retain and reverify signed proof
  // on startup recovery and rollback as well as before the first activation.
  internal static byte[] PreparePublicHot(string zip,string year,string tag,string commit,WFAS.HotUpdate.ReleaseChannel installedChannel) {
   if(busy||recoveryPending||active==null||!RunningContract(year))
    throw new InvalidOperationException("Public hot candidate requires a stable idle session.");
   var current=active.A.GetName().Version;
   var package=WFAS.HotUpdate.PublicSignedReceiver.Receive(zip,WFAS.HotUpdate.PublicProduct.PBCord,year,installedChannel,tag,commit,current);
   var bytes=WFAS.HotUpdate.PublicHotPackageEvidence.Prepare(package,WFAS.HotUpdate.PublicProduct.PBCord,year,installedChannel,typeof(App).Assembly.Location);
#if REVIT2024
   var evidence=WorkerGate.Require("PBCord",typeof(App).Assembly.Location,active.Bytes,bytes,1);
#else
   if(active.Pe==null)throw new InvalidDataException("Missing active baseline.");
   var evidence=WFAS.HotUpdate.HotContractPeGate.InspectCore(bytes,"PBCord",year,null,active.Pe,current);
#endif
   if(evidence.Version!=new Version(package.Version.ToString(3)+".0")||evidence.Version<=current)
    throw new InvalidDataException("Signed release/core version mismatch.");
   return bytes;
  }
  static Entry Read(string path,string year,string expectedHash=null,Version minimumExclusive=null,bool simpleApproved=false) {
   if(!RunningContract(year))throw new RestartRequiredException("Несовместимый контракт текущего сеанса.");
   if(new FileInfo(path).Length>64L*1024*1024)throw new InvalidOperationException("Core exceeds 64 MiB limit.");
   byte[] bytes;
   using(var input=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read)){
    if(input.Length<=0||input.Length>64L*1024*1024)throw new InvalidOperationException("Invalid core size.");
    bytes=new byte[(int)input.Length];
    int offset=0;while(offset<bytes.Length){int n=input.Read(bytes,offset,bytes.Length-offset);if(n==0)throw new EndOfStreamException();offset+=n;}
    if(input.ReadByte()!=-1)throw new IOException("Core changed while reading.");
   }
   string hash; using(var sha=SHA256.Create()) hash=Convert.ToBase64String(sha.ComputeHash(bytes));
   if(expectedHash!=null && !String.Equals(hash,expectedHash,StringComparison.Ordinal)) throw new InvalidOperationException("SHA256 mismatch");
   if(File.Exists(BlockPath(year,hash)))throw new InvalidOperationException("Core blocked after initialization failure.");
#if !REVIT2024
   WFAS.HotUpdate.HotContractPeGate.Evidence inspected=null;
#endif
if(!simpleApproved){
#if REVIT2024
   // A queued/recovered legacy core may never bypass the accepted baseline or worker gate.
   string installed=Path.Combine(Path.GetDirectoryName(typeof(App).Assembly.Location),"PBCord.dll");
   if(active==null && !string.Equals(Path.GetFullPath(path),Path.GetFullPath(installed),StringComparison.OrdinalIgnoreCase))
    throw new RestartRequiredException("Нет исходного установленного ядра для MetadataWorker.");
   if(active!=null && active.Hash!=hash){
    try{
     var evidence=WorkerGate.Require("PBCord",typeof(App).Assembly.Location,active.Bytes,bytes,(byte)(minimumExclusive==null?2:1));
     if(minimumExclusive!=null && evidence.Version<=minimumExclusive)throw new InvalidDataException("Версия не новее активной.");
    }catch(WFAS.HotUpdate.MetadataWorkerPendingException){throw;}
    catch(Exception){throw new RestartRequiredException("MetadataWorker: предварительная проверка не пройдена. Требуется полная установка.");}
   }
#else
   try {
    if(active!=null && active.Pe==null)throw new InvalidDataException("Missing active core metadata.");
    inspected=WFAS.HotUpdate.HotContractPeGate.InspectCore(bytes,"PBCord",year,null,active?.Pe,minimumExclusive);
   } catch(Exception) { throw new RestartRequiredException("Предварительная проверка метаданных ядра не пройдена. Требуется полная установка."); }
#endif
   }
   var old=Loaded.FirstOrDefault(x=>x.Hash==hash);
   if(old!=null) {
    ValidateLoaded(old.A,year,hash,expectedHash,minimumExclusive);
    return old;
   }
   // Reject obvious identity/version mismatches before loading into the permanent session.
#if REVIT2024
   if(active==null){
    var identity=AssemblyName.GetAssemblyName(path);
    if(identity.Name!="PBCord" || (minimumExclusive!=null && identity.Version<=minimumExclusive))
     throw new InvalidOperationException("Incompatible identity or non-newer version.");
   }
#endif
   // The loaded bytes remain authoritative; the path may have changed since inspection.
   if(Loaded.Count>=Limit) throw new RestartRequiredException("Лимит загрузок за сеанс. Используйте откат или перезапустите Revit.");
   if(Loaded.Sum(x=>(long)(x.Bytes?.Length??0))+bytes.Length>RetainedByteLimit)throw new RestartRequiredException("Лимит сохранённых байтов ядра. Перезапустите Revit.");
   var a=Assembly.Load(bytes); var e=new Entry{A=a,Hash=hash,Path=path,Bytes=bytes}; Loaded.Add(e);
#if !REVIT2024
   e.Pe=inspected;
#endif
   try {
    // The local DLL-only protocol assumes a reviewed core and unchanged running loader.
    ValidateLoaded(a,year,hash,expectedHash,minimumExclusive);
   } catch { e.Hash=null; e.Bytes=null; throw; }
   return e;
  }
  static string UpdateRoot(string year) => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"PBCord","HotUpdate",year);
  static string BlockPath(string year,string hash) => Path.Combine(UpdateRoot(year),"blocked_"+hash.Replace('/','_').Replace('+','-').TrimEnd('=')+".txt");
  static void Block(string year,Entry entry) {
   Directory.CreateDirectory(UpdateRoot(year));
   File.WriteAllText(BlockPath(year,entry.Hash),DateTime.UtcNow.ToString("O"));
  }
  // Only remove acknowledged, old, inactive packages. Unacknowledged staging is owned by Developer Center.
  static void Cleanup(string year) {
   try {
    var root=UpdateRoot(year);
    if(!Directory.Exists(root))return;
    var keep=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    foreach(var name in new[]{"active.txt","pending.txt","active.txt.bak"}) {
     var pointer=Path.Combine(root,name);
     if(!File.Exists(pointer))continue;
     var lines=File.ReadAllLines(pointer);
     if(lines.Length<2||!Guid.TryParseExact(lines[0],"N",out var id))return;
     keep.Add(id.ToString("N"));
    }
    foreach(var entry in Loaded)if(entry.Path!=null)keep.Add(Path.GetFileName(Path.GetDirectoryName(entry.Path)));
    foreach(var dir in new DirectoryInfo(root).GetDirectories()) {
     if(!Guid.TryParseExact(dir.Name,"N",out _)||keep.Contains(dir.Name)||dir.LastWriteTimeUtc>DateTime.UtcNow.AddDays(-30))continue;
     if((dir.Attributes&FileAttributes.ReparsePoint)!=0)continue;
     if(!File.Exists(Path.Combine(root,"status_"+dir.Name+".txt")))continue;
      var files=dir.GetFiles();
      var allowed=new HashSet<string>(new[]{"PBCord.dll","package.zip","simple.approval","baseline.dll"},StringComparer.OrdinalIgnoreCase);
      if(dir.GetDirectories().Length!=0||files.Length==0||files.Any(f=>!allowed.Contains(f.Name)||(f.Attributes&FileAttributes.ReparsePoint)!=0)||!files.Any(f=>f.Name=="PBCord.dll"))continue;
      foreach(var file in files)file.Delete();dir.Delete(false);
    }
   }catch(Exception ex){Log("Cleanup: "+ex.GetType().Name);}
  }
  static void Persist(string year,string value) {
   string root=UpdateRoot(year); Directory.CreateDirectory(root);
   string target=Path.Combine(root,"active.txt"),temp=target+"."+Guid.NewGuid().ToString("N");
   try { File.WriteAllText(temp,value); if(File.Exists(target)) File.Replace(temp,target,target+".bak"); else File.Move(temp,target); }
   finally { if(File.Exists(temp)) File.Delete(temp); }
  }
  // Persist the exact selected bytes, not a mutable external build path.
   static void PersistEntry(string year,Entry entry) {
    var root=UpdateRoot(year);
    var installed=Path.Combine(Path.GetDirectoryName(typeof(App).Assembly.Location),"PBCord.dll");
    if(entry.Path!=null&&String.Equals(Path.GetFullPath(entry.Path),Path.GetFullPath(installed),StringComparison.OrdinalIgnoreCase)){
     foreach(var name in new[]{"active.txt","active.txt.bak"}){var p=Path.Combine(root,name);if(File.Exists(p))File.Delete(p);}
     return;
    }
    var bytes=entry.Bytes;
    string hash; using(var sha=SHA256.Create())hash=Convert.ToBase64String(sha.ComputeHash(bytes));
    if(hash!=entry.Hash)throw new InvalidOperationException("Selected core file changed on disk.");
    if(!String.IsNullOrEmpty(entry.ApprovalId)&&HashHex(entry.PackageHash)&&entry.ApprovalChannel=="main"){
     Persist(year,String.Join(Environment.NewLine,new[]{entry.ApprovalId,hash,entry.PackageHash,entry.A.GetName().Version.ToString(3),entry.ApprovalChannel}));
     return;
    }
    var id=Guid.NewGuid().ToString("N");
    var folder=Path.Combine(root,id); Directory.CreateDirectory(folder);
    File.WriteAllBytes(Path.Combine(folder,"PBCord.dll"),bytes);
    Persist(year,id+Environment.NewLine+hash+Environment.NewLine+"selected");
   }
  static void Ensure(string year) {
   if(active!=null&&!recoveryPending)return;
   recoveryPending=false;
   Exception baseFailure=null;
   if(active==null)try { active=Read(Path.Combine(Path.GetDirectoryName(typeof(App).Assembly.Location),"PBCord.dll"),year); }
   catch(Exception ex){baseFailure=ex;Log("Installed core unavailable: "+ex.GetType().Name);}
   string root=UpdateRoot(year);
   foreach(var name in new[]{"active.txt","active.txt.bak"}) {
    try {
     var pointer=Path.Combine(root,name);
     if(!File.Exists(pointer))continue;
      var lines=File.ReadAllLines(pointer);
      if(!Guid.TryParseExact(lines[0],"N",out var id))continue;
      Entry next;
      if(lines.Length==5&&lines[4]=="main"&&HashHex(lines[2])){
       Version requestVersion;
       if(!System.Version.TryParse(lines[3]+".0",out requestVersion)||requestVersion.ToString(3)!=lines[3])continue;
       string job=Path.Combine(root,id.ToString("N"));
       string baselinePath=Path.Combine(job,"baseline.dll");
       byte[] baseline=ReadCoreBytes(baselinePath);
       Version baselineVersion=AssemblyName.GetAssemblyName(baselinePath).Version;
       next=ReadSimple(Path.Combine(job,"PBCord.dll"),year,lines[1],id.ToString("N"),lines[4],lines[2],baseline,baselineVersion,requestVersion);
      }else{
       if((lines.Length!=2&&!(lines.Length==3&&lines[2]=="selected")))continue;
       next=Read(Path.Combine(root,id.ToString("N"),"PBCord.dll"),year,lines[1],lines.Length==3?null:active?.A.GetName().Version);
      }
      if(next!=active){if(active!=null)History.Push(active);active=next;trial=History.Count>0;}
      activeRequestId=(lines.Length==2||lines.Length==5)?id.ToString("N"):null;
     if(name!="active.txt")Log("Recovered backup core pointer");
     return;
    }
#if REVIT2024
    catch(WFAS.HotUpdate.MetadataWorkerPendingException){recoveryPending=true;return;}
#endif
    catch(Exception ex){Log(ex.ToString());}
   }
   if(active==null)throw new InvalidOperationException("Нет совместимого ядра PBCord. Восстановите установку.",baseFailure);
  }
  static DateTime nextPoll=DateTime.MinValue;
  static string lastRequest;
  internal static void Poll(UIApplication ui) {
   if(busy || DateTime.UtcNow<nextPoll) return;
   nextPoll=DateTime.UtcNow.AddSeconds(3);
   busy=true;
   try {
    string year=ui.Application.VersionNumber;
    // A single acknowledgement cannot represent multiple Revit processes.
    if(System.Diagnostics.Process.GetProcessesByName("Revit").Length!=1) return;
    if(ui.Application.Documents.Cast<Document>().Any(d=>d.IsModifiable)) return;
    if(recoveryPending){Ensure(year);if(recoveryPending)return;}
    string root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"PBCord","HotUpdate",year);
    string request=Path.Combine(root,"pending.txt");
    if(!File.Exists(request)) return;
    using(var lease=new FileStream(Path.Combine(root,"publish.lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None)){
    if(!File.Exists(request))return;
     var lines=File.ReadAllLines(request);
     if((lines.Length!=2&&lines.Length!=5)||!Guid.TryParseExact(lines[0],"N",out var id)) return;
     bool simple=lines.Length==5;
     Version requestVersion=null;
     if(simple&&(!HashHex(lines[2])||lines[4]!="main"||!System.Version.TryParse(lines[3]+".0",out requestVersion)||requestVersion.ToString(3)!=lines[3]))return;
     string key=String.Join(":",lines);
    if(key==lastRequest) return;
    string ackPath=Path.Combine(root,"status_"+id.ToString("N")+".txt");
    // A session-limit request becomes eligible again only after a new process/session.
    if(File.Exists(ackPath)&&File.ReadAllText(ackPath).Trim()!="restart_required")return;
    string status="failed";
    try {
     Ensure(year);
     if(recoveryPending)return;
     string path=Path.Combine(root,id.ToString("N"),"PBCord.dll");
      var next=simple
       ?ReadSimple(path,year,lines[1],id.ToString("N"),lines[4],lines[2],active.Bytes,active.A.GetName().Version,requestVersion)
       :Read(path,year,lines[1],String.Equals(active.Hash,lines[1],StringComparison.Ordinal)?null:active.A.GetName().Version);
      if(next!=active)Persist(year,simple?String.Join(Environment.NewLine,new[]{lines[0],lines[1],lines[2],lines[3],lines[4]}):lines[0]+Environment.NewLine+lines[1]);
     if(next!=active) { History.Push(active); active=next; trial=true; }
     activeRequestId=id.ToString("N");
     status="activated";
     Log("Automatic activation "+Version(active));
    }
#if REVIT2024
    catch(WFAS.HotUpdate.MetadataWorkerPendingException){return;}
#endif
    catch(RestartRequiredException ex){status="restart_required";Log(ex.ToString());}
    catch(Exception ex) { Log(ex.ToString()); }
    WriteStatus(year,id.ToString("N"),status);
    lastRequest=key;
    Cleanup(year);
    }
   } catch(Exception ex) { Log(ex.ToString()); }
   finally { busy=false; }
  }
  static void WriteStatus(string year,string id,string status) {
   var target=Path.Combine(UpdateRoot(year),"status_"+id+".txt");
   var temp=target+"."+Guid.NewGuid().ToString("N");
   try{File.WriteAllText(temp,status);if(File.Exists(target))File.Replace(temp,target,null);else File.Move(temp,target);}
   finally{if(File.Exists(temp))File.Delete(temp);}
  }
  static void Rollback(string year,bool blockFailed) {
   if(History.Count==0)throw new InvalidOperationException("Нет предыдущего ядра.");
   var previous=History.Peek();
   // History contains only entries accepted by this session's loader.
   if(!Loaded.Contains(previous))throw new RestartRequiredException("Откат возможен только к ранее принятой в этом сеансе версии.");
   ValidateLoaded(previous.A,year,previous.Hash,previous.Hash,null);
   if(File.Exists(BlockPath(year,previous.Hash)))throw new InvalidOperationException("Rollback target is blocked.");
   var failedHash=active.Hash;
   Exception persistenceFailure=null;
   if(blockFailed){
    try{Block(year,active);}catch(Exception ex){persistenceFailure=ex;Log("Rollback block: "+ex.Message);}
    try{PersistEntry(year,previous);}catch(Exception ex){persistenceFailure=ex;Log("Rollback persistence: "+ex.Message);}
   }else PersistEntry(year,previous);
   active=History.Pop();trial=false;
   var request=activeRequestId;activeRequestId=active.ApprovalId;
   if(request!=null)try{WriteStatus(year,request,"rolled_back");}catch(Exception ex){Log("Rollback status: "+ex.Message);}
   // A duplicate accepted request may not have replaced the active pointer.
   try{
    string pending=Path.Combine(UpdateRoot(year),"pending.txt");
    if(File.Exists(pending)){
     var lines=File.ReadAllLines(pending);
     if((lines.Length==2||lines.Length==5)&&lines[1]==failedHash&&Guid.TryParseExact(lines[0],"N",out var id)){
      string ack=Path.Combine(UpdateRoot(year),"status_"+id.ToString("N")+".txt");
      if(File.Exists(ack)&&File.ReadAllText(ack).Trim()=="activated")WriteStatus(year,id.ToString("N"),"rolled_back");
     }
    }
   }catch(Exception ex){Log("Rollback pending status: "+ex.Message);}
   if(persistenceFailure!=null)throw new IOException("Предыдущее ядро восстановлено в текущем сеансе, но сохранение отката не удалось. Проверьте журнал и установку.",persistenceFailure);
  }
  public static Result Run(int index,ExternalCommandData data,ref string message,ElementSet elements) {
   if(WFAS.Update.Revit.VersionedPort.Active)return WFAS.Update.Revit.VersionedPort.Run(index==3?"PBCord.LowHeightEditCommand":Names[index],data,ref message,elements);
   if(busy) return Result.Cancelled; busy=true;
   try {
    var year=data.Application.Application.VersionNumber;
    Ensure(year);
    IExternalCommand cmd;
    try {
     cmd=(IExternalCommand)Activator.CreateInstance(active.A.GetType(index==3 ? "PBCord.LowHeightEditCommand" : Names[index],true));
    } catch(Exception ex) {
     if(trial && History.Count>0 && System.Diagnostics.Process.GetProcessesByName("Revit").Length==1) {
      Rollback(year,true);
      Log("Initialization rollback: "+ex.GetType().Name);
      message="Не удалось инициализировать новое ядро. Предыдущая версия восстановлена. Запустите инструмент повторно.";
      return Result.Failed;
     }
     throw;
    }
    var result=cmd.Execute(data,ref message,elements);
    if(result==Result.Succeeded)trial=false;
    return result;
   }
   catch(Exception ex) { Log(ex.ToString()); message=ex.Message; return Result.Failed; } finally { busy=false; }
  }
  internal static Version CurrentVersion => active != null ? active.A.GetName().Version : AssemblyName.GetAssemblyName(Path.Combine(Path.GetDirectoryName(typeof(App).Assembly.Location),"PBCord.dll")).Version;
  public static Result Manage(int action,ExternalCommandData data) {
   if(WFAS.Update.Revit.VersionedPort.Active)return WFAS.Update.Revit.VersionedPort.Show();
   if(busy) return Result.Cancelled; busy=true;
   try {
    string year=data.Application.Application.VersionNumber;
    if(action!=2 && System.Diagnostics.Process.GetProcessesByName("Revit").Length!=1)throw new InvalidOperationException("Для переключения ядра оставьте один экземпляр Revit.");
    if(data.Application.Application.Documents.Cast<Document>().Any(d=>d.IsModifiable)) throw new InvalidOperationException("Закройте текущую транзакцию.");
    Ensure(year);
    if(action==0) { TaskDialog.Show("PBCord","Локальная загрузка DLL отключена. Используйте Developer Center."); return Result.Cancelled; } else if(action==1 && History.Count>0) { Rollback(year,false); Log("Rollback "+Version(active)); }
    TaskDialog.Show("PBCord", "Ядро: "+Version(active)+"\nФайл: "+active.Path+"\nЗагрузок: "+Loaded.Count+" / "+Limit+"\nДоступно откатов: "+History.Count+"\nВыбранная версия ядра сохраняется между сеансами."); return Result.Succeeded;
   } catch(Exception ex) { Log(ex.ToString()); TaskDialog.Show("PBCord",ex.Message); return Result.Cancelled; } finally { busy=false; }
  }
  sealed class Owner:WF.IWin32Window { public IntPtr Handle {get;} public Owner(IntPtr h){Handle=h;} }
 }
 [Transaction(TransactionMode.Manual)] public sealed class Clear:IExternalCommand { public Result Execute(ExternalCommandData d,ref string m,ElementSet e)=>Core.Run(0,d,ref m,e); }
 [Transaction(TransactionMode.Manual)] public sealed class Low:IExternalCommand { public Result Execute(ExternalCommandData d,ref string m,ElementSet e)=>Core.Run(1,d,ref m,e); }
 [Transaction(TransactionMode.Manual)] public sealed class Ceil:IExternalCommand { public Result Execute(ExternalCommandData d,ref string m,ElementSet e)=>Core.Run(2,d,ref m,e); }
 [Transaction(TransactionMode.Manual)] public sealed class Edit:IExternalCommand { public Result Execute(ExternalCommandData d,ref string m,ElementSet e)=>Core.Run(3,d,ref m,e); }
 [Transaction(TransactionMode.Manual)] public sealed class Update:IExternalCommand { public Result Execute(ExternalCommandData d,ref string m,ElementSet e)=>Core.Manage(0,d); }
 [Transaction(TransactionMode.Manual)] public sealed class Back:IExternalCommand { public Result Execute(ExternalCommandData d,ref string m,ElementSet e)=>Core.Manage(1,d); }
 [Transaction(TransactionMode.Manual)] public sealed class Info:IExternalCommand { public Result Execute(ExternalCommandData d,ref string m,ElementSet e)=>Core.Manage(2,d); }
}
