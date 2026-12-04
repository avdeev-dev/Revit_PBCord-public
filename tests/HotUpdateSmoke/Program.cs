using System;
using System.IO;
using System.Text;
using WFAS.HotUpdate;
class Program {
 static void Check(bool ok,string name){if(!ok)throw new Exception(name);}
 static void Main(string[] args){
  int count=0;
  for(int mask=0;mask<128;mask++){
   bool B(int i)=>(mask&(1<<i))!=0;
   var expected=(mask&7)!=7?UpdateDecision.Reject:(mask&56)!=56?UpdateDecision.RestartRequired:!B(6)?UpdateDecision.WaitForIdle:UpdateDecision.Eligible;
   Check(UpdatePolicy.Evaluate(B(0),B(1),B(2),B(3),B(4),B(5),B(6))==expected,"Policy mask "+mask);count++;
  }
  using(var s=new MemoryStream())Check(UpdatePolicy.Sha256(s)=="e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855","Empty SHA256");
  using(var s=new MemoryStream(Encoding.ASCII.GetBytes("abc")))Check(UpdatePolicy.Sha256(s)=="ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad","abc SHA256");
  LoaderStorageTests.Run();
  StorageProbe.Year=args.Length>1?args[1]:"2024";
  LifecycleTests.Run(args[0]);
  SimpleLifecycleTests.Run(args[0]);
  Console.WriteLine("PASS: "+(count+2)+" policy/hash checks; not Revit runtime tests.");
 }
}