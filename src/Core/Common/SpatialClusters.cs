using System;
using System.Collections.Generic;
using Autodesk.Revit.DB;
namespace PBCord {
 internal static class SpatialClusters {
  internal static List<List<T>> Group<T>(List<T> parts, Func<T,XYZ> point, double distance) =>
   WFAS.Geometry.SpatialClusters.Group(parts, item => { var p=point(item); return new WFAS.Geometry.Point3(p.X,p.Y,p.Z); }, distance);
 }
}
