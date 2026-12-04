using System;
using System.IO;
using System.Linq;
using System.Reflection;
using WFAS.Update;
using WFAS.Update.PortMetadata;
static class Program
{
    static int count;
    static void Check(bool ok,string label){if(!ok)throw new Exception(label);count++;Console.WriteLine("PASS "+label);}
    static void Reject(Action action,string label){try{action();}catch(InvalidOperationException){Check(true,label);return;}catch(InvalidDataException){Check(true,label);return;}throw new Exception(label);}
    static VerifiedPackage Read(string folder,string product,int year,Version version,Channel channel,PackageLayout layout)
    {
        string stem=ReleaseDescriptor.AssetStem(product,year,version);
        var descriptor=ReleaseDescriptor.Decode(File.ReadAllBytes(Path.Combine(folder,stem+"-release.txt")));
        var id=descriptor.Identity;
        Check(id.Product==product&&id.RevitYear==year&&id.Version==version&&id.Channel==channel&&id.Contract==2,"release identity "+channel+" "+version);
        var p=PackageVerifier.Verify(File.ReadAllBytes(Path.Combine(folder,stem+".zip")),id,layout);
        Check(p.Paths.Count==4,"DLL-only package "+channel+" "+version);
        return p;
    }
    static void Metadata(VerifiedPackage a,VerifiedPackage b,VerifiedPackage c,PackageLayout layout)
    {
        var ab=a.CopyFile(layout.CorePath);var bb=b.CopyFile(layout.CorePath);var cb=c.CopyFile(layout.CorePath);
        string product=a.Identity.Product,year=a.Identity.RevitYear.ToString();
        var baseline=HotContractPeGate.InspectCore(ab,product,year,null,null,null);
        var next=HotContractPeGate.InspectCore(bb,product,year,null,baseline,baseline.Version);
        var last=HotContractPeGate.InspectCore(cb,product,year,null,next,next.Version);
        Check(next.Version.ToString(3)==b.Identity.Version.ToString(3)&&last.Version.ToString(3)==c.Identity.Version.ToString(3),"actual core PE sequential compatibility");
        Check(string.Equals(baseline.Digest,a.Identity.CoreHash,StringComparison.OrdinalIgnoreCase),"exact baseline digest");
        Check(HotContractPeGate.InspectCore(ab,product,year,null,next,null).Version==baseline.Version,"actual rollback compatibility");
        Reject(()=>HotContractPeGate.InspectCore(ab,product,year,null,next,next.Version),"older candidate rejected");
#if NETFRAMEWORK
        string dir=Path.Combine(Path.GetTempPath(),"wfas-port-48-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(dir);
        string path=Path.Combine(dir,Path.GetFileName(layout.LoaderPath));File.WriteAllBytes(path,a.CopyFile(layout.LoaderPath));
        var domain=AppDomain.CreateDomain("WFAS.Port.Smoke",null,new AppDomainSetup{ApplicationBase=AppDomain.CurrentDomain.BaseDirectory});
        try{
            var test=(IsolatedHost)domain.CreateInstanceAndUnwrap(typeof(IsolatedHost).Assembly.FullName,typeof(IsolatedHost).FullName);
            Check(test.Run(path,product,ab,bb,cb,a.Identity.CoreHash,b.Identity.CoreHash,baseline.Version.ToString(),next.Version.ToString(),last.Version.ToString()),"actual net48 loader embedded bridge; no dependency leak");
        }finally{AppDomain.Unload(domain);Directory.Delete(dir,true);}
#endif
    }
    static int Main(string[] args)
    {
        string root=args[0],product=args[1];int year=int.Parse(args[2]);var v=Version.Parse(args[3]);var hot1=Version.Parse(args[4]);var hot2=Version.Parse(args[5]);var full=Version.Parse(args[6]);
        var layout=new PackageLayout(args[7],args[8],args[9],args[10]);
        var stable=Read(Path.Combine(root,"STABLE_CANDIDATE"),product,year,v,Channel.Stable,layout);
        var alpha=Read(Path.Combine(root,"ALPHA_CANDIDATE"),product,year,v,Channel.Alpha,layout);
        var b=Read(Path.Combine(root,"TEST_HOT_ONLY"),product,year,hot1,Channel.Stable,layout);
        var c=Read(Path.Combine(root,"TEST_HOT_ONLY"),product,year,hot2,Channel.Stable,layout);
        var d=Read(Path.Combine(root,"TEST_FULL_ONLY"),product,year,full,Channel.Stable,layout);
        Check(stable.Identity.ArchiveHash==alpha.Identity.ArchiveHash&&stable.Identity.Key!=alpha.Identity.Key,"same payload distinct channel keys");
        Check(stable.Identity.LoaderHash==b.Identity.LoaderHash&&b.Identity.LoaderHash==c.Identity.LoaderHash,"same actual loader for hot");
        Check(stable.Identity.BootstrapHash==d.Identity.BootstrapHash&&stable.Identity.LoaderHash!=d.Identity.LoaderHash,"changed loader full candidate");
        Metadata(stable,b,c,layout);
        Check(UpdatePolicy.Evaluate(stable.Identity,b.Identity,Channel.Stable,true,true)==UpdateKind.Hot,"product hot contract eligible");
        Check(UpdatePolicy.Evaluate(stable.Identity,d.Identity,Channel.Stable,true,true)==UpdateKind.NextStart,"changed loader requires restart");
        string temp=Path.Combine(Path.GetTempPath(),"wfas-port-"+Guid.NewGuid().ToString("N"));
        try{
            var store=new VersionStore(temp,product,year,layout);
            using(var tx=store.Open()){
                tx.Initialize(stable,true);
                tx.Stage(b,Channel.Stable,true,true);
                Reject(()=>tx.BeginTrial(b.Identity,Channel.Stable,true,true,false,false),"hot requires safe idle");
                tx.BeginTrial(b.Identity,Channel.Stable,true,true,false,true);tx.Confirm(b.Identity);
                tx.Stage(c,Channel.Stable,true,true);tx.BeginTrial(c.Identity,Channel.Stable,true,true,false,true);tx.Confirm(c.Identity);
                Check(tx.ReadState().Previous.Equals(b.Identity),"successive hot state");
                tx.Rollback(b.Identity,true,false,true);
                Check(tx.ReadState().Active.Equals(b.Identity),"accepted hot rollback");
                tx.Stage(d,Channel.Stable,true,false);
            }
            using(var trial=new BootstrapCoordinator(store,Channel.Stable,stable.Identity.BootstrapHash,(id,path)=>File.Exists(path)).Prepare()){
                Check(trial.Mode==StartupMode.Trial&&trial.Selected.Equals(d.Identity),"full candidate startup selected");
                trial.ConfirmInitialized(d.Identity);
            }
            using(var tx=store.Open()){
                tx.StageChannelSwitch(alpha,true,true);
                Reject(()=>tx.BeginTrial(alpha.Identity,Channel.Alpha,true,true,false,true),"channel switch not hot");
            }
            using(var trial=new BootstrapCoordinator(store,Channel.Stable,stable.Identity.BootstrapHash,(id,path)=>File.Exists(path),true).Prepare()){
                Check(trial.Selected.Equals(alpha.Identity),"explicit alpha startup trial");
                trial.ConfirmInitialized(alpha.Identity);
            }
            using(var tx=store.Open()){
                Check(tx.ReadState().Active.Equals(alpha.Identity)&&tx.ReadState().Previous.Equals(d.Identity),"alpha retains accepted stable");
                tx.Cleanup();
                var usage=tx.MeasureStorage();
                Check(usage.Complete&&usage.MeasuredBytes==Directory.GetFiles(temp,"*",SearchOption.AllDirectories).Sum(p=>new FileInfo(p).Length),"exact retained bytes");
            }
        }finally{if(Directory.Exists(temp))Directory.Delete(temp,true);}
        Console.WriteLine("PASS "+count+" actual DLL package/metadata/storage assertions. No live Revit execution.");
        return 0;
    }
}
#if NETFRAMEWORK
namespace System.Runtime.CompilerServices { internal static class IsExternalInit {} }
public sealed class IsolatedHost:MarshalByRefObject
{
    public override object InitializeLifetimeService()=>null;
    public bool Run(string path,string product,byte[] ab,byte[] bb,byte[] cb,string ah,string bh,string av,string bv,string cv)
    {
        var loader=Assembly.LoadFrom(path);
        var bridge=loader.GetType("WFAS.Update.PortMetadata.VersionedMetadata48",true).GetMethod("Verify",BindingFlags.Public|BindingFlags.Static);
        bool V(byte[] x,byte[] y,string h,string from,string to,bool rollback)=>(bool)bridge.Invoke(null,new object[]{x,y,product,h,from,to,rollback});
        bool ok=V(ab,bb,ah,av,bv,false)&&V(bb,cb,bh,bv,cv,false)&&V(bb,ab,bh,bv,av,true)&&!V(ab,bb,bh,av,bv,false);
        var forbidden=new[]{"WFAS.Port.Metadata48","System.Reflection.Metadata","System.Collections.Immutable","System.Memory","System.Buffers","System.Numerics.Vectors","System.Runtime.CompilerServices.Unsafe","RevitAPI","RevitAPIUI"};
        return ok&&!AppDomain.CurrentDomain.GetAssemblies().Any(x=>forbidden.Contains(x.GetName().Name,StringComparer.OrdinalIgnoreCase));
    }
}
#endif
