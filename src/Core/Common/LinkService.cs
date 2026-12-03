using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.Revit.DB;

namespace PBCord
{
    public class LinkInfo
    {
        public RevitLinkType Type;
        public List<RevitLinkInstance> Instances = new List<RevitLinkInstance>();
        public string TypeName, Title, Group;
        public bool Loaded;
        public override string ToString() => TypeName;
    }

    public class LinkCategory
    {
        public ElementId Id; public string Name;
        public override string ToString() => Name;
    }

    public enum LinkOp { Hide, Show, HalftoneOn, HalftoneOff, ByHost, ByLinkView, Reset, HideInLinks }

    /// <summary>Операции со связями на видах (то, что позволяет Revit API).</summary>
    public static class LinkService
    {
        // ------------------------------------------------------------ чтение

        public static List<LinkInfo> ReadLinks(Document doc, LinkSettings s)
        {
            var instances = new FilteredElementCollector(doc).OfClass(typeof(RevitLinkInstance)).Cast<RevitLinkInstance>().ToList();
            var byType = instances.ToLookup(i => i.GetTypeId());
            var list = new List<LinkInfo>();
            foreach (RevitLinkType t in new FilteredElementCollector(doc).OfClass(typeof(RevitLinkType)))
            {
                if (t.IsNestedLink) continue;
                var li = new LinkInfo { Type = t, TypeName = t.Name };
                li.Instances = byType[t.Id].ToList();
                var ld = li.Instances.Select(i => i.GetLinkDocument()).FirstOrDefault(d => d != null);
                li.Loaded = ld != null;
                li.Title = ld?.Title ?? System.IO.Path.GetFileNameWithoutExtension(t.Name);
                li.Group = s.GroupOf(li.TypeName, li.Title);
                list.Add(li);
            }
            return list.OrderBy(l => l.TypeName, NaturalComparer.Instance).ToList();
        }

    }
}
