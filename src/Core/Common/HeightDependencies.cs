using System;
using System.Linq;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using Autodesk.Revit.DB;
namespace PBCord {
public class HlPattern
    {
        public ElementId Id; public string Name; public bool Solid; public bool Model;
        public override string ToString() => Solid ? "<Сплошная заливка>" : Name + (Model ? "  (модель)" : "");
    }
public static class HighlightService {
public static List<HlPattern> Patterns(Document doc)
        {
            var list = new FilteredElementCollector(doc).OfClass(typeof(FillPatternElement)).Cast<FillPatternElement>()
                .Select(f => { var fp = f.GetFillPattern(); return new HlPattern { Id = f.Id, Name = f.Name, Solid = fp.IsSolidFill, Model = fp.Target == FillPatternTarget.Model }; })
                .ToList();
            var solid = list.FirstOrDefault(p => p.Solid);
            var rest = list.Where(p => !p.Solid).OrderBy(p => p.Model).ThenBy(p => p.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
            if (solid != null) rest.Insert(0, solid);
            return rest;
        }
}
public class NaturalComparer : IComparer<string>
    {
        public static readonly NaturalComparer Instance = new NaturalComparer();
        static readonly Regex Chunks = new Regex(@"\d+|\D+");

        public int Compare(string x, string y)
        {
            if (x == y) return 0;
            if (x == null) return -1;
            if (y == null) return 1;
            var a = Chunks.Matches(x); var b = Chunks.Matches(y);
            for (int i = 0; i < Math.Min(a.Count, b.Count); i++)
            {
                string p = a[i].Value, q = b[i].Value;
                int c = char.IsDigit(p[0]) && char.IsDigit(q[0]) && p.Length < 10 && q.Length < 10
                    ? long.Parse(p).CompareTo(long.Parse(q))
                    : string.Compare(p, q, StringComparison.CurrentCultureIgnoreCase);
                if (c != 0) return c;
            }
            return a.Count.CompareTo(b.Count);
        }
    }
}
