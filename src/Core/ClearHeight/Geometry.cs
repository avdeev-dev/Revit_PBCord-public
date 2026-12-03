using System;
using System.Collections.Generic;
using Autodesk.Revit.DB;

namespace PBCord
{
    /// <summary>Габарит в координатах текущей модели (футы).</summary>
    public struct Box
    {
        public double MinX, MinY, MinZ, MaxX, MaxY, MaxZ;

        internal WFAS.Geometry.Bounds3 ToBounds() => new WFAS.Geometry.Bounds3(new WFAS.Geometry.Point3(MinX,MinY,MinZ),new WFAS.Geometry.Point3(MaxX,MaxY,MaxZ));
        public bool ContainsXY(double x, double y) => x >= MinX && x <= MaxX && y >= MinY && y <= MaxY;

        /// <summary>Габарит элемента связи, пересчитанный в координаты текущей модели.</summary>
        public static Box FromBoundingBox(BoundingBoxXYZ bb, Transform toHost)
        {
            Transform t = toHost.Multiply(bb.Transform);
            var bounds = new WFAS.Geometry.Bounds3(
                new WFAS.Geometry.Point3(bb.Min.X, bb.Min.Y, bb.Min.Z),
                new WFAS.Geometry.Point3(bb.Max.X, bb.Max.Y, bb.Max.Z));
            var host = bounds.Transform(p =>
            {
                XYZ q = t.OfPoint(new XYZ(p.X, p.Y, p.Z));
                return new WFAS.Geometry.Point3(q.X, q.Y, q.Z);
            });
            return new Box
            {
                MinX = host.Min.X, MinY = host.Min.Y, MinZ = host.Min.Z,
                MaxX = host.Max.X, MaxY = host.Max.Y, MaxZ = host.Max.Z
            };
        }
    }

    /// <summary>Простой пространственный индекс по XY.</summary>
    public class Grid2D<T>
    {
        readonly WFAS.Geometry.SpatialGrid2D<T> grid;
        public Grid2D(double cell) { grid=new WFAS.Geometry.SpatialGrid2D<T>(cell); }
        public void Add(T item, Box b) => grid.Add(item,b.ToBounds());
        public List<T> Query(double x,double y) => grid.QueryPoint(x,y);
    }
}
