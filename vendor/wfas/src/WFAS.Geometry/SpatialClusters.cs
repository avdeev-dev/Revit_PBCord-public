using System;
using System.Collections.Generic;
using System.Linq;
namespace WFAS.Geometry {
 public static class SpatialClusters {
  public static List<List<T>> Group<T>(List<T> parts, Func<T,Point3> point, double distance) {
   if(distance<=0 || parts.Count<=1) return new List<List<T>> {parts};
   var parent=Enumerable.Range(0,parts.Count).ToArray();
   int Find(int i) { while(parent[i]!=i) i=parent[i]=parent[parent[i]]; return i; }
   var cells=new Dictionary<(long,long),List<int>>();
   var points=parts.Select(point).ToArray();
   for(int i=0;i<points.Length;i++) {
    var p=points[i]; long x=(long)Math.Floor(p.X/distance), y=(long)Math.Floor(p.Y/distance);
    for(int dx=-1;dx<=1;dx++) for(int dy=-1;dy<=1;dy++) {
     if(!cells.TryGetValue((x+dx,y+dy),out var list)) continue;
     foreach(int j in list) { double a=p.X-points[j].X,b=p.Y-points[j].Y; if(a*a+b*b<=distance*distance) { int r=Find(i),q=Find(j); if(r!=q) parent[Math.Max(r,q)]=Math.Min(r,q); } }
    }
    if(!cells.TryGetValue((x,y),out var own)) cells[(x,y)]=own=new List<int>(); own.Add(i);
   }
   return Enumerable.Range(0,parts.Count).GroupBy(Find).Select(g=>g.Select(i=>parts[i]).ToList()).ToList();
  }
 }
}
