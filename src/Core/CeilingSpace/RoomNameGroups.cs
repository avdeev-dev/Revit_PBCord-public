using System;
using System.Collections.Generic;
using System.Linq;

namespace PBCord
{
    internal static class RoomNameGroups
    {
        internal static string Normalize(string value)=>(value??"").Trim();
        internal static List<(string name,int count)> Group(IEnumerable<string> names)=>
            names.Select(Normalize).Where(n=>n.Length>0).GroupBy(n=>n,StringComparer.OrdinalIgnoreCase)
                 .Select(g=>(name:g.First(),count:g.Count())).OrderBy(g=>g.name,StringComparer.CurrentCultureIgnoreCase).ToList();
        internal static bool ContainsAll(IEnumerable<string> available,IEnumerable<string> selected)=>
            new HashSet<string>(available,StringComparer.OrdinalIgnoreCase).IsSupersetOf(selected);
        internal static bool FloorMayIncludeCeiling(string floorLink,long floorCategory,string floorWorkset,
            string ceilingLink,long ceilingCategory,string ceilingWorkset)=>
            string.Equals(floorLink,ceilingLink,StringComparison.Ordinal)&&floorCategory==ceilingCategory&&
            (string.IsNullOrEmpty(floorWorkset)||string.IsNullOrEmpty(ceilingWorkset)||
             string.Equals(floorWorkset,ceilingWorkset,StringComparison.OrdinalIgnoreCase));
        internal static string Encode(IEnumerable<string> names)=>string.Join("|",names.OrderBy(n=>n,StringComparer.OrdinalIgnoreCase).Select(Uri.EscapeDataString));
        internal static HashSet<string> Decode(string value)=>new HashSet<string>((value??"").Split('|').Where(n=>n.Length>0).Select(Uri.UnescapeDataString).Select(Normalize).Where(n=>n.Length>0),StringComparer.OrdinalIgnoreCase);
    }
}
