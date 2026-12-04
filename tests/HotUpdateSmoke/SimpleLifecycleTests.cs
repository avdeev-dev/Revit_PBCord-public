using System;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using Autodesk.Revit.UI;
using WFAS.HotUpdate;
static class SimpleLifecycleTests {
 static void Check(bool ok,string name){if(!ok)throw new Exception(name);Console.WriteLine("PASS: "+name);}
 static string B64(byte[] b){using(var h=SHA256.Create())return Convert.ToBase64String(h.ComputeHash(b));}
 public static void Run(string fixtures){
  string root=Path.Combine(Path.GetTempPath(),"pbcord-simple-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(root);
  try{
   StorageProbe.Reset();StorageProbe.Root=root;StorageProbe.Installed=Path.Combine(fixtures,"base","PBCord.dll");
   byte[] baseline=File.ReadAllBytes(StorageProbe.Installed),next=File.ReadAllBytes(Path.Combine(fixtures,"next","PBCord.dll"));
   byte[] loader=File.ReadAllBytes(typeof(StorageProbe).Assembly.Location);
   string year=StorageProbe.Year,packageHash=new string('A',64);
   var ui=new UIApplication();
   StorageProbe.Start();Check(StorageProbe.Current=="1.0.0.0","Simple installed baseline");
   string Queue(int mode){
    string id=Guid.NewGuid().ToString("N"),job=Path.Combine(root,id);Directory.CreateDirectory(job);
    File.WriteAllBytes(Path.Combine(job,"PBCord.dll"),next);
    File.WriteAllBytes(Path.Combine(job,"baseline.dll"),baseline);
    if(mode!=0){
     var receipt=new SimpleUpdateApproval("PBCord",year,"main",id,packageHash,
      SimpleUpdateApproval.Hash(loader),mode==2?new string('B',64):SimpleUpdateApproval.Hash(baseline),
      SimpleUpdateApproval.Hash(next),"upgrade",new Version(1,0,0,0),new Version(2,0,0,0));
     SimpleApprovalStore.Write(root,receipt);
    }
    File.WriteAllLines(Path.Combine(root,"pending.txt"),new[]{id,B64(next),packageHash,"2.0.0","main"});
    return Path.Combine(root,"status_"+id+".txt");
   }
   string status=Queue(0);StorageProbe.Tick(ui);
   Check(File.ReadAllText(status)=="failed"&&StorageProbe.Current=="1.0.0.0","Simple rejects missing approval");
   status=Queue(2);StorageProbe.Tick(ui);
   Check(File.ReadAllText(status)=="failed"&&StorageProbe.Current=="1.0.0.0","Simple rejects wrong baseline hash");
   status=Queue(1);StorageProbe.Tick(ui);
   Check(File.ReadAllText(status)=="activated"&&StorageProbe.Current=="2.0.0.0","Simple accepts exact receipt");
   StorageProbe.Reset();StorageProbe.Start();
   Check(StorageProbe.Current=="2.0.0.0","Simple restart restores exact approval");
   StorageProbe.Back();
   Check(StorageProbe.Current=="1.0.0.0"&&File.ReadAllText(status)=="rolled_back","Simple rollback to installed baseline");
   Check(!File.Exists(Path.Combine(root,"active.txt"))&&!File.Exists(Path.Combine(root,"active.txt.bak")),"Simple baseline rollback clears active pointers");
   StorageProbe.Reset();StorageProbe.Start();StorageProbe.Tick(ui);
   Check(StorageProbe.Current=="1.0.0.0","Simple rollback survives restart");
  }finally{StorageProbe.Reset();Directory.Delete(root,true);}
 }
}
