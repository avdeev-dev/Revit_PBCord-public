from pathlib import Path
here=Path(__file__).resolve().parent
source=(here.parents[1]/'src/Loader/Loader.cs').read_text(encoding='utf-8-sig')
start=source.index('  static readonly string[] Names=')
end=source.index('  public static Result Manage(',start)
methods=source[start:end]
a=methods.index('  static void Log(')
z=methods.index('  static bool Unified(',a)
methods=methods[:a]+'  static void Log(string s) { Console.WriteLine(s); }\n'+methods[z:]
# This harness exercises storage and the real PE policy, not the Windows
# Worker subprocess or the unaccepted signed public activation candidate.
a=methods.index('  // Candidate evidence only;')
z=methods.index('  static Entry Read(',a)
methods=methods[:a]+methods[z:]
methods=methods.replace('typeof(App).Assembly','typeof(StorageProbe).Assembly')

a=methods.index('  static string UpdateRoot(')
z=methods.index('  static string BlockPath(',a)
methods=methods[:a]+'  static string UpdateRoot(string year)=>Root;\n'+methods[z:]
methods=methods.replace('Path.Combine(Path.GetDirectoryName(typeof(StorageProbe).Assembly.Location),"PBCord.dll")','Installed').replace('Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"PBCord","HotUpdate",year)','Root').replace('System.Diagnostics.Process.GetProcessesByName("Revit").Length','ProcessCount')
methods=methods.replace('static void Cleanup(', 'public static void Cleanup(').replace('static void Persist(', 'public static void Persist(')
(here/'StorageProbe.g.cs').write_text('''using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Collections.Generic;
using System.Security.Cryptography;
using Autodesk.Revit.UI;
using Autodesk.Revit.DB;
static class StorageProbe {
 public static string Root,Installed,Year="2024";
 public static int ProcessCount=1;
 public static void Reset(){active=null;activeRequestId=null;History.Clear();Loaded.Clear();busy=false;recoveryPending=false;trial=false;lastRequest=null;nextPoll=DateTime.MinValue;}
 public static void Tick(UIApplication ui){nextPoll=DateTime.MinValue;Poll(ui);}
 public static string Current=>active?.A.GetName().Version.ToString();
 public static int Count=>Loaded.Count;
 public static void Start()=>Ensure(Year);
 public static void Back()=>Rollback(Year,false);
 public static void Load(string path)=>Read(path,Year);
'''+methods+'\n}',encoding='utf-8')
