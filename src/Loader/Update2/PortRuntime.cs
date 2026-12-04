using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Autodesk.Revit.UI.Events;
using WFAS.Update.PortMetadata;

namespace WFAS.Update.Revit
{
    // Legacy queues never participate in the versioned route.
    internal sealed class PortRuntime
    {
        readonly object gate=new object();
        readonly string product,year,coreName,loaderName,modeKey;
        readonly string[] commands;
        readonly List<Entry> loaded=new List<Entry>();
        readonly HashSet<string> rejected=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        Entry active;
        bool executing,idle;
        DateTime nextPoll;
        sealed class Entry { internal Assembly Assembly; internal byte[] Bytes; internal string Hash; }
        public PortRuntime(string product,string year,string coreName,string loaderName,string modeKey,string[] commands)
        {
            this.product=product;this.year=year;this.coreName=coreName;this.loaderName=loaderName;this.modeKey=modeKey;this.commands=commands;
        }
        static string Hash(byte[] data)
        {
            using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(data)).Replace("-","").ToLowerInvariant();
        }
        static byte[] Read(string path)
        {
            for(string p=Path.GetFullPath(path);!string.IsNullOrEmpty(p);p=Path.GetDirectoryName(p))
                if((File.GetAttributes(p)&FileAttributes.ReparsePoint)!=0)throw new InvalidDataException("Reparse point.");
            using(var f=new FileStream(path,FileMode.Open,FileAccess.Read,FileShare.Read)){
                if(f.Length<=0||f.Length>64L*1024*1024)throw new InvalidDataException("Core size.");
                var data=new byte[(int)f.Length];int offset=0;
                while(offset<data.Length){int n=f.Read(data,offset,data.Length-offset);if(n==0)throw new EndOfStreamException();offset+=n;}
                if(f.ReadByte()!=-1)throw new InvalidDataException("Core changed.");
                return data;
            }
        }
        static string Meta(Assembly assembly,string key)
        {
            return assembly.GetCustomAttributes<AssemblyMetadataAttribute>().SingleOrDefault(a=>a.Key==key)?.Value;
        }
        void Validate(Assembly assembly,Version expected)
        {
            if(assembly.GetName().Name!=coreName||assembly.GetName().Version!=expected||
                Meta(assembly,"RevitVersion")!=year||Meta(assembly,"WFASHotContractSchema")!="1"||
                Meta(assembly,"WFASHotContractProduct")!=product||Meta(assembly,"WFASHotContractRevision")!="2"||
                (product=="PBCord"&&Meta(assembly,"PBCordHotContract")!="2"))
                throw new InvalidDataException("Core identity or contract.");
            foreach(string name in commands){
                var type=assembly.GetType(name,true);
                if(type.IsAbstract||!typeof(IExternalCommand).IsAssignableFrom(type)||type.GetConstructor(Type.EmptyTypes)==null)
                    throw new InvalidDataException("Command contract: "+name);
            }
        }
        public Assembly Initialize(string path,string hash,string version)
        {
            lock(gate){
                if(active!=null)throw new InvalidOperationException("Already initialized.");
                var bytes=Read(path);
                if(Hash(bytes)!=hash)throw new InvalidDataException("Initial Core SHA256.");
                if(AppDomain.CurrentDomain.GetAssemblies().Any(a=>!a.IsDynamic&&a.GetName().Name==coreName))
                    throw new InvalidOperationException("Another Core is already loaded.");
                var assembly=Assembly.Load(bytes);
                Validate(assembly,Version.Parse(version+".0"));
                active=new Entry{Assembly=assembly,Bytes=bytes,Hash=hash};loaded.Add(active);
                AppDomain.CurrentDomain.SetData(modeKey+".CanHot",(Func<byte[],string,string,bool,bool>)CanHot);
                AppDomain.CurrentDomain.SetData(modeKey+".Activate",(Func<byte[],string,string,bool,Action,bool>)Activate);
                return assembly;
            }
        }
        bool CanHot(byte[] bytes,string baselineHash,string version,bool rollback)
        {
            lock(gate){
                if(active==null||bytes==null||bytes.Length==0||bytes.Length>64*1024*1024||active.Hash!=baselineHash)return false;
                try{
                    string hash=Hash(bytes);
                    if(rejected.Contains(hash)||hash==active.Hash)return false;
                    var target=Version.Parse(version+".0");var current=active.Assembly.GetName().Version;
                    if(rollback?target>=current:target<=current)return false;
                    var old=loaded.FirstOrDefault(x=>x.Hash==hash);
                    if(old==null&&(loaded.Count+rejected.Count>=12||loaded.Sum(x=>(long)x.Bytes.Length)+bytes.Length>128L*1024*1024||
                        loaded.Any(x=>x.Assembly.GetName().Version==target)))return false;
#if REVIT2024
                    return VersionedMetadata48.Verify(active.Bytes,bytes,product,active.Hash,current.ToString(),target.ToString(),rollback);
#else
                    var baseline=HotContractPeGate.InspectCore(active.Bytes,product,year,null,null,null);
                    if(baseline.Version!=current||!string.Equals(baseline.Digest,active.Hash,StringComparison.OrdinalIgnoreCase))return false;
                    var candidate=HotContractPeGate.InspectCore(bytes,product,year,null,baseline,rollback?null:current);
                    return candidate.Version==target;
#endif
                }catch(Exception ex){Trace.WriteLine(ex);return false;}
            }
        }
        bool Activate(byte[] bytes,string hash,string version,bool rollback,Action commit)
        {
            lock(gate){
                if(!idle||executing||commit==null||!CanHot(bytes,hash,version,rollback))return false;
                string digest=Hash(bytes);
                try{
                    var target=loaded.FirstOrDefault(x=>x.Hash==digest);
                    if(target==null){
                        var assembly=Assembly.Load(bytes);
                        target=new Entry{Assembly=assembly,Bytes=(byte[])bytes.Clone(),Hash=digest};
                        loaded.Add(target);
                    }
                    Validate(target.Assembly,Version.Parse(version+".0"));
                    commit();
                    active=target;
                    return true;
                }catch(Exception ex){rejected.Add(digest);Trace.WriteLine(ex);return false;}
            }
        }
        public Result Run(string name,ExternalCommandData data,ref string message,ElementSet elements)
        {
            Assembly assembly;
            lock(gate){if(executing||idle||active==null||!commands.Contains(name,StringComparer.Ordinal))return Result.Cancelled;
                executing=true;assembly=active.Assembly;}
            try{
                var command=(IExternalCommand)Activator.CreateInstance(assembly.GetType(name,true));
                return command.Execute(data,ref message,elements);
            }catch(Exception ex){Trace.WriteLine(ex);message=ex.Message;return Result.Failed;}
            finally{lock(gate)executing=false;}
        }
        public Result Show()
        {
            var show=AppDomain.CurrentDomain.GetData(modeKey+".Check") as Action;
            if(show==null)return Result.Cancelled;
            show();return Result.Succeeded;
        }
        bool Own(Type t)
        {
            string n=t.Assembly.GetName().Name;
            return n==coreName||n==loaderName||n==loaderName.Replace(".Loader",".Bootstrap");
        }
        bool Safe(UIApplication ui)
        {
            var processes=Process.GetProcessesByName("Revit");
            try{if(processes.Length!=1)return false;}finally{foreach(var p in processes)p.Dispose();}
            if(ui.Application.Documents.Cast<Document>().Any(d=>d.IsModifiable))return false;
            foreach(System.Windows.Forms.Form f in System.Windows.Forms.Application.OpenForms)if(f.Visible&&Own(f.GetType()))return false;
            var wpf=System.Windows.Application.Current;
            if(wpf!=null){
                if(!wpf.Dispatcher.CheckAccess())return false;
                foreach(System.Windows.Window w in wpf.Windows)if(w.IsVisible&&Own(w.GetType()))return false;
            }
            return true;
        }
        public void OnIdle(object sender,IdlingEventArgs args)
        {
            if(!(sender is UIApplication ui))return;
            lock(gate){
                if(executing||idle||DateTime.UtcNow<nextPoll)return;
                nextPoll=DateTime.UtcNow.AddSeconds(3);idle=true;
            }
            try{if(Safe(ui))(AppDomain.CurrentDomain.GetData(modeKey+".Idle") as Action)?.Invoke();}
            catch(Exception ex){Trace.WriteLine(ex);}
            finally{lock(gate)idle=false;}
        }
        public void Shutdown()
        {
            AppDomain.CurrentDomain.SetData(modeKey+".CanHot",null);
            AppDomain.CurrentDomain.SetData(modeKey+".Activate",null);
        }
    }
}
