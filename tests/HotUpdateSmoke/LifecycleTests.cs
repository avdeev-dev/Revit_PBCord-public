using System;
using System.IO;
using System.Security.Cryptography;
using Autodesk.Revit.UI;
using Autodesk.Revit.DB;
static class LifecycleTests {
 static void Check(bool ok,string name){if(!ok)throw new Exception(name);Console.WriteLine("PASS: "+name);}
 public static void Run(string fixtures){
  var root=Path.Combine(Path.GetTempPath(),"pbcord-lifecycle-"+Guid.NewGuid().ToString("N"));
  Directory.CreateDirectory(root);
  try{
   StorageProbe.Reset();StorageProbe.Root=root;StorageProbe.Installed=Path.Combine(fixtures,"base","PBCord.dll");
   var ui=new UIApplication();
   StorageProbe.Start();Check(StorageProbe.Current=="1.0.0.0","installed baseline");
   string Queue(string name,bool corrupt=false,bool wrongHash=false){
    var id=Guid.NewGuid().ToString("N");var dir=Directory.CreateDirectory(Path.Combine(root,id));
    var bytes=File.ReadAllBytes(Path.Combine(fixtures,name,"PBCord.dll"));
    string hash;using(var sha=SHA256.Create())hash=Convert.ToBase64String(sha.ComputeHash(bytes));
    if(corrupt)bytes[0]^=255;
    File.WriteAllBytes(Path.Combine(dir.FullName,"PBCord.dll"),bytes);
    File.WriteAllLines(Path.Combine(root,"pending.txt"),new[]{id,wrongHash?"bad":hash});
    return Path.Combine(root,"status_"+id+".txt");
   }
   var status=Queue("next");
   ui.Application.Documents.Add(new Document{IsModifiable=true});
   StorageProbe.Tick(ui);Check(!File.Exists(status),"transaction defers activation");
   ui.Application.Documents.Clear();StorageProbe.ProcessCount=2;
   StorageProbe.Tick(ui);Check(!File.Exists(status),"multiple hosts defer activation");
   StorageProbe.ProcessCount=1;
   using(var lease=new FileStream(Path.Combine(root,"publish.lock"),FileMode.OpenOrCreate,FileAccess.ReadWrite,FileShare.None)){
    StorageProbe.Tick(ui);Check(!File.Exists(status),"publisher lock defers activation");
   }
   StorageProbe.Tick(ui);
   Check(File.ReadAllText(status)=="activated"&&StorageProbe.Current=="2.0.0.0","activate newer DLL");
   int count=StorageProbe.Count;
   status=Queue("next");StorageProbe.Tick(ui);Check(File.ReadAllText(status)=="activated"&&StorageProbe.Count==count,"duplicate reuses loaded DLL");
   status=Queue("next",true);StorageProbe.Tick(ui);Check(File.ReadAllText(status)=="failed","corrupt duplicate rejected");
   foreach(var name in new[]{"base","wrongyear","wrongcontract"}){
    status=Queue(name);StorageProbe.Tick(ui);Check(File.ReadAllText(status)=="restart_required"&&StorageProbe.Current=="2.0.0.0","reject "+name+" by PE policy");
   }
   status=Queue("broken",false,true);StorageProbe.Tick(ui);Check(File.ReadAllText(status)=="failed","reject wrong hash");
   status=Queue("broken");StorageProbe.Tick(ui);Check(File.ReadAllText(status)=="activated","activate trial");
   string msg="";var data=new ExternalCommandData();
   Check(StorageProbe.Run(1,data,ref msg,new ElementSet())==Result.Failed&&StorageProbe.Current=="2.0.0.0","constructor failure rolls back");
   Check(File.ReadAllText(status)=="rolled_back","rollback acknowledgement");
   status=Queue("broken");StorageProbe.Tick(ui);Check(File.ReadAllText(status)=="failed","blocked DLL rejected");
   Check(StorageProbe.Run(1,data,ref msg,new ElementSet())==Result.Succeeded,"restored command executes");
   StorageProbe.Reset();StorageProbe.Start();Check(StorageProbe.Current=="2.0.0.0","selected version survives simulated restart");
   File.Copy(Path.Combine(root,"active.txt"),Path.Combine(root,"active.txt.bak"),true);
   File.WriteAllText(Path.Combine(root,"active.txt"),"invalid");
   StorageProbe.Reset();StorageProbe.Start();Check(StorageProbe.Current=="2.0.0.0","backup recovery");
   StorageProbe.Installed=Path.Combine(root,"missing.dll");
   StorageProbe.Reset();StorageProbe.Start();Check(StorageProbe.Current=="2.0.0.0","recover without installed DLL");
   StorageProbe.Installed=Path.Combine(fixtures,"base","PBCord.dll");
   File.Delete(Path.Combine(root,"active.txt"));File.Delete(Path.Combine(root,"active.txt.bak"));
   StorageProbe.Reset();StorageProbe.Start();
   status=Queue("next");StorageProbe.Tick(ui);StorageProbe.Back();
   Check(StorageProbe.Current=="1.0.0.0"&&File.ReadAllText(status)=="rolled_back","manual rollback and acknowledgement");
   var variant=Directory.CreateDirectory(Path.Combine(root,"variant")).FullName;
   var variantDll=Path.Combine(variant,"PBCord.dll");
   File.Copy(Path.Combine(fixtures,"broken","PBCord.dll"),variantDll);
   using(var fs=File.Open(variantDll,FileMode.Append))fs.WriteByte(77);
   status=Queue(variant);StorageProbe.Tick(ui);
   Check(File.ReadAllText(status)=="activated","activate distinct failing core");
   using(var held=new FileStream(Path.Combine(root,"active.txt"),FileMode.Open,FileAccess.Read,FileShare.None)){
    Check(StorageProbe.Run(1,data,ref msg,new ElementSet())==Result.Failed&&StorageProbe.Current=="1.0.0.0","in-memory rollback despite pointer write failure");
   }
   StorageProbe.Reset();StorageProbe.Start();
   Check(StorageProbe.Current=="1.0.0.0","blocked core not restored after failed persistence");
   status=Queue("execfailure");StorageProbe.Tick(ui);
   Check(File.ReadAllText(status)=="activated"&&StorageProbe.Current=="5.0.0.0","activate execution failure fixture");
   Check(StorageProbe.Run(2,data,ref msg,new ElementSet())==Result.Failed&&StorageProbe.Current=="5.0.0.0","execution failure does not retry or automatically roll back");
   File.Delete(Path.Combine(root,"active.txt"));File.Delete(Path.Combine(root,"active.txt.bak"));
   string copy=Path.Combine(root,"limit.dll");
   void Reject(Action action,string expected){
    try{action();}catch(InvalidOperationException ex){Check(ex.Message.Contains(expected),"limit: "+expected);return;}
    throw new Exception("Expected rejection: "+expected);
   }
   StorageProbe.Reset();
   for(int i=0;i<12;i++){
    File.Copy(StorageProbe.Installed,copy,true);
    using(var fs=File.Open(copy,FileMode.Append))fs.WriteByte((byte)i);
    StorageProbe.Load(copy);
   }
   File.Copy(StorageProbe.Installed,copy,true);
   Reject(()=>StorageProbe.Load(copy),"Лимит загрузок");
   StorageProbe.Reset();StorageProbe.Start();
   for(int i=0;i<11;i++){File.Copy(StorageProbe.Installed,copy,true);using(var fs=File.Open(copy,FileMode.Append))fs.WriteByte((byte)i);StorageProbe.Load(copy);}
   status=Queue("next");StorageProbe.Tick(ui);
   Check(File.ReadAllText(status)=="restart_required"&&StorageProbe.Current=="1.0.0.0","queue signals restart at session limit");
   StorageProbe.Tick(ui);Check(File.ReadAllText(status)=="restart_required","no retry in exhausted session");
   StorageProbe.Reset();StorageProbe.Start();StorageProbe.Tick(ui);
   Check(File.ReadAllText(status)=="activated"&&StorageProbe.Current=="2.0.0.0","queued core activates after simulated restart");
   StorageProbe.Reset();
   File.Copy(StorageProbe.Installed,copy,true);
   using(var fs=File.OpenWrite(copy))fs.SetLength(64L*1024*1024+1);
   Reject(()=>StorageProbe.Load(copy),"64 MiB");
   StorageProbe.Reset();
   for(int i=0;i<3;i++){
    File.Copy(StorageProbe.Installed,copy,true);
    using(var fs=File.OpenWrite(copy))fs.SetLength(48L*1024*1024+i);
    if(i<2)StorageProbe.Load(copy);
    else Reject(()=>StorageProbe.Load(copy),"Лимит сохранённых байтов");
   }
  }finally{StorageProbe.Reset();Directory.Delete(root,true);}
 }
}