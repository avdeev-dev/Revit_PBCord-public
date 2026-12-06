using System;
using System.IO;
using System.Linq;
using System.Globalization;
using System.Collections.Generic;
namespace PBCord
{
    internal static class LegacySettingsStore
    {
        const string VersionKey="WFASFormat";
        static string[] Lines(string text)=>text.Split(new[]{"\r\n","\n","\r"},StringSplitOptions.RemoveEmptyEntries);
        static readonly HashSet<string> Flags=new HashSet<string>("Prism Paint Delete UseTarget2 SkipVert VisibleOnly Light HatchElements ZoneColors LightDepth LightSet Spread Combine DriveDepth AreaMode PaintZone Below Above PaintCeil SetByHost ExcludeFloor UseRooms".Split(' '));
        static readonly HashSet<string> Numbers=new HashSet<string>("PrismH Cluster Dedupe VertDeg Gap".Split(' '));
        static bool InRange(string key,decimal n)
        {
            switch(key){
                case "PrismH":return n>=100&&n<=20000;
                case "VertDeg":return n>=5&&n<=89;
                case "Gap":return n>=0&&n<=2000;
                default:return n>=0&&n<=100000;
            }
        }
        static bool Valid(string text,string[] required)
        {
            if(string.IsNullOrWhiteSpace(text))return false;
            var lines=Lines(text);
            var versions=lines.Where(l=>l.StartsWith(VersionKey+"\t",StringComparison.Ordinal)).ToArray();
            if(versions.Any(l=>l!=VersionKey+"\t1"))throw new NotSupportedException("Unsupported settings version.");
            var seen=new HashSet<string>();
            foreach(var line in lines)
            {
                var p=line.Split('\t');
                if(p.Length<2)return false;
                bool repeated=p[0]=="Src"||p[0]=="Group"||p[0]=="Override"||p[0]=="CheckedGroup"||p[0]=="CheckedCategory";
                if(!seen.Add(repeated?p[0]+"\t"+p[1]:p[0]))return false;
                if(!repeated&&p.Length!=2)return false;
                if(p[0]=="Src"&&(p.Length!=7||p[1].Length==0||(p[2]!="0"&&p[2]!="1")||!byte.TryParse(p[4],out _)||!byte.TryParse(p[5],out _)||!byte.TryParse(p[6],out _)))return false;
                if(Flags.Contains(p[0])&&(p.Length!=2||(p[1]!="0"&&p[1]!="1")))return false;
                if(Numbers.Contains(p[0])&&(p.Length!=2||!decimal.TryParse(p[1],NumberStyles.Float,CultureInfo.InvariantCulture,out var number)||!InRange(p[0],number)))return false;
                if((p[0]=="LabelMode"||p[0]=="HeightFrom")&&(p.Length!=2||!int.TryParse(p[1],out var mode)||mode<0||mode>2))return false;
                if(p[0]=="Zone"||p[0]=="CeilColor")
                {
                    if(p.Length!=2)return false;
                    var rgb=p[1].Split(',');
                    if(rgb.Length!=3||rgb.Any(v=>!byte.TryParse(v,out _)))return false;
                }
                if((p[0]=="Group"||p[0]=="Override")&&(p.Length!=3||string.IsNullOrWhiteSpace(p[1])))return false;
            }
            return versions.Length<=1&&lines.All(l=>l.IndexOf('\t')>0)&&required.All(key=>lines.Count(l=>l.StartsWith(key+"\t",StringComparison.Ordinal))==1);
        }
        // Transfer one settings profile; no model changes and no arbitrary archive extraction.
        internal static void Export(string path,string destination,params string[] required)
        {
            var content=WFAS.Settings.AtomicSettings.ForExistingPath(path).ReadValidated(s=>Valid(s,required));
            if(content==null)throw new FileNotFoundException("No saved settings to export.");
            var sourceFull=Path.GetFullPath(path);var destinationFull=Path.GetFullPath(destination);
            var folder=Path.GetDirectoryName(sourceFull);
            var protectedNames=new[]{"low_height.ini","above_ceiling.ini","links.ini",Path.GetFileName(sourceFull)};
            if(string.Equals(Path.GetDirectoryName(destinationFull),folder,StringComparison.OrdinalIgnoreCase)
                &&protectedNames.Any(name=>string.Equals(Path.GetFileName(destinationFull),name,StringComparison.OrdinalIgnoreCase)
                    ||Path.GetFileName(destinationFull).StartsWith(name+".",StringComparison.OrdinalIgnoreCase)
                    &&(Path.GetFileName(destinationFull).Equals(name+".bak",StringComparison.OrdinalIgnoreCase)
                       ||Path.GetFileName(destinationFull).Equals(name+".lock",StringComparison.OrdinalIgnoreCase)
                       ||Path.GetFileName(destinationFull).StartsWith(name+".corrupt.",StringComparison.OrdinalIgnoreCase))))
                throw new IOException("Choose an export file outside managed settings and backups.");
            WFAS.Settings.AtomicSettings.ForExistingPath(destination).Write(content,s=>Valid(s,required));
        }
        internal static void Import(string path,string source,params string[] required)
        {
            if(new FileInfo(source).Length>4*1024*1024)throw new InvalidDataException("Settings file too large.");
            var content=File.ReadAllText(source);
            if(!Valid(content,required))throw new InvalidDataException("Invalid settings profile.");
            var store=WFAS.Settings.AtomicSettings.ForExistingPath(path);
            var expected=store.ReadValidated(s=>Valid(s,required));
            store.WriteIfUnchanged(content,s=>Valid(s,required),expected);
        }
        internal static string[] Read(string path,out string snapshot,params string[] required)
        {
            var text=WFAS.Settings.AtomicSettings.ForExistingPath(path).ReadValidated(s=>Valid(s,required));
            snapshot=text;
            return text==null?new string[0]:Lines(text);
        }
        internal static void Write(string path,string content,ref string snapshot,params string[] required)
        {
            var next=VersionKey+"\t1"+Environment.NewLine+content;
            WFAS.Settings.AtomicSettings.ForExistingPath(path).WriteIfUnchanged(next,s=>Valid(s,required),snapshot);
            snapshot=next;
        }
    }
}
