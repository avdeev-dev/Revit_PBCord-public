using System;
using WFAS.Geometry;
var b = new Bounds3(new Point3(0,0,0),new Point3(4,2,1));
var r = b.Transform(p=>new Point3(-p.Y,p.X,p.Z));
if(r.Min.X!=-2 || r.Max.X!=0 || r.Min.Y!=0 || r.Max.Y!=4) throw new Exception("Rotation");
var q=b.Transform(p=>new Point3(p.X-p.Y,p.X+p.Y,p.Z));
if(q.Min.X!=-2 || q.Max.X!=4 || q.Max.Y!=6) throw new Exception("Eight corners");
if(!b.Overlaps(new Bounds3(new Point3(4,0,0),new Point3(5,1,1)))) throw new Exception("Touch");
if(b.Overlaps(new Bounds3(new Point3(5,0,0),new Point3(6,1,1)))) throw new Exception("Separated");
if(!b.Overlaps(new Bounds3(new Point3(5,0,0),new Point3(6,1,1)),1)) throw new Exception("Tolerance");
Console.WriteLine("Geometry smoke tests passed");

var grid=new WFAS.Geometry.SpatialGrid2D<int>(10);
var bounds=new WFAS.Geometry.Bounds3(new WFAS.Geometry.Point3(-10,-1,0),new WFAS.Geometry.Point3(10,1,1));
grid.Add(1,bounds);grid.Add(2,bounds);
if(grid.QueryPoint(-10,0).Count!=2 || grid.QueryPoint(10,0)[1]!=2 || grid.QueryPoint(20,0).Count!=0)throw new System.Exception("Grid boundary/order failure");
var reflected=bounds.Transform(p=>new WFAS.Geometry.Point3(-p.X+5,p.Y,p.Z));
if(reflected.Min.X!=-5||reflected.Max.X!=15)throw new System.Exception("Reflection failure");

var clusterPoints=new System.Collections.Generic.List<Point3>{new Point3(-1,0,0),new Point3(0,0,100),new Point3(1,0,0),new Point3(5,0,0)};
var clusters=SpatialClusters.Group(clusterPoints,p=>p,1);
if(clusters.Count!=2||clusters[0].Count!=3||clusters[1].Count!=1)throw new Exception("XY transitive clustering");
if(grid.ReferenceCount!=12||grid.CellCount!=6)throw new Exception("Grid counters");
bool rejected=false;
try { grid.Add(3,new Bounds3(new Point3(0,0,0),new Point3(10000000,10000000,1))); } catch(InvalidOperationException){rejected=true;}
if(!rejected||grid.ReferenceCount!=12)throw new Exception("Grid budget");
