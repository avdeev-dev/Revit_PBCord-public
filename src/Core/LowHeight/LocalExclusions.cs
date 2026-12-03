using System;
using System.Collections.Generic;
using System.Linq;
using System.IO;
using System.Text;
using System.Security.Cryptography;
using System.Globalization;
using Autodesk.Revit.DB;
using WF = System.Windows.Forms;

namespace PBCord
{
    internal static class LocalExclusions
    {
        static string Hash(string value)
        {
            using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(value))).Replace("-", "");
        }
        internal static string Bounds(Box b) => string.Join(",", new[] { b.MinX,b.MinY,b.MinZ,b.MaxX,b.MaxY,b.MaxZ }.Select(x => x.ToString("R", CultureInfo.InvariantCulture)));
        internal static string Identity(Document host, Element e, ElementId instance)
        {
            return (instance == null || instance == ElementId.InvalidElementId ? "host" : host.GetElement(instance)?.UniqueId ?? "unknown") + "|" + e.UniqueId;
        }
        internal static string FileFor(Document doc, View view)
        {
            string path = doc.PathName;
            return string.IsNullOrWhiteSpace(path) ? null : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PBCord", "Exclusions", Hash(path + "|" + doc.ProjectInformation.UniqueId + "|" + view.UniqueId) + ".txt");
        }
        internal static HashSet<string> Load(string file) => new HashSet<string>(file != null && File.Exists(file) ? File.ReadAllLines(file) : new string[0], StringComparer.Ordinal);
        internal static string Key(LhZone z, LhPart p) => Hash(z.Identity + "|" + Bounds(z.B) + "|" + p.Identity + "|" + p.GeometryKey);
        internal static void Save(string file, HashSet<string> saved)
        {
            if (file == null) return;
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            string temp = file + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try { File.WriteAllLines(temp, saved.OrderBy(x => x)); if (File.Exists(file)) File.Replace(temp, file, null); else File.Move(temp, file); }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        }
        internal static List<LhZone> Filter(List<LhZone> raw, HashSet<string> saved, List<string> log)
        {
            int count = 0;
            var result = new List<LhZone>();
            foreach (var z in raw)
            {
                var copy = new LhZone { Target=z.Target, Identity=z.Identity, Set=z.Set, ZoneSolid=z.ZoneSolid, B=z.B };
                foreach (var p in z.Parts)
                {
                    if (saved.Contains(Key(z,p))) { count++; continue; }
                    copy.Parts.Add(p); copy.Models.Add(p.Src.Group.Length > 0 ? p.Src.Group : p.Src.Name);
                    if (p.MinZ < copy.LowestZ) { copy.LowestZ=p.MinZ; copy.LowestPoint=p.Point; }
                }
                result.Add(copy);
            }
            log.Add("Локально исключено участков: " + count);
            return result;
        }
    }
}
