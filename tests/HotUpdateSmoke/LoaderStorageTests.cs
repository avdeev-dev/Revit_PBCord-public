using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
static class LoaderStorageTests {
 public static void Run(){
  var root=Path.Combine(Path.GetTempPath(),"pbcord-test-"+Guid.NewGuid().ToString("N"));
  Directory.CreateDirectory(root);
  try {
   StorageProbe.Root=root;
   string a=Guid.NewGuid().ToString("N"),b=Guid.NewGuid().ToString("N");
   string hash=Convert.ToBase64String(HashBytes(new byte[]{1,2,3}));
   string first=a+Environment.NewLine+hash,second=b+Environment.NewLine+hash;
   StorageProbe.Persist("2024",first);
   StorageProbe.Persist("2024",second);
   Check(File.ReadAllText(Path.Combine(root,"active.txt"))==second,"active pointer");
   Check(File.ReadAllText(Path.Combine(root,"active.txt.bak"))==first,"backup pointer");
   string Package(string id,bool ack,bool old){
    var d=Directory.CreateDirectory(Path.Combine(root,id));
    File.WriteAllBytes(Path.Combine(d.FullName,"PBCord.dll"),new byte[]{1,2,3});
    if(ack)File.WriteAllText(Path.Combine(root,"status_"+id+".txt"),"activated");
    d.LastWriteTimeUtc=DateTime.UtcNow.AddDays(old?-40:0);
    return d.FullName;
   }
   var active=Package(b,true,true);var backup=Package(a,true,true);
   var pendingId=Guid.NewGuid().ToString("N");var pending=Package(pendingId,true,true);
   File.WriteAllText(Path.Combine(root,"pending.txt"),pendingId+Environment.NewLine+hash);
   var stale=Package(Guid.NewGuid().ToString("N"),true,true);
   var fresh=Package(Guid.NewGuid().ToString("N"),true,false);
   var unack=Package(Guid.NewGuid().ToString("N"),false,true);
   StorageProbe.Cleanup("2024");
   Check(!Directory.Exists(stale),"old acknowledged package removed");
   foreach(var d in new[]{active,backup,pending,fresh,unack})Check(Directory.Exists(d),"protected package "+d);
   var guarded=Package(Guid.NewGuid().ToString("N"),true,true);
   File.WriteAllText(Path.Combine(root,"pending.txt"),"invalid");
   StorageProbe.Cleanup("2024");
   Check(Directory.Exists(guarded),"malformed pointer prevents deletion");
   Console.WriteLine("PASS: 9 loader storage assertions");
  }finally{Directory.Delete(root,true);}
 }
 static byte[] HashBytes(byte[] bytes){using(var sha=SHA256.Create())return sha.ComputeHash(bytes);}
 static void Check(bool ok,string name){if(!ok)throw new Exception(name);}
}