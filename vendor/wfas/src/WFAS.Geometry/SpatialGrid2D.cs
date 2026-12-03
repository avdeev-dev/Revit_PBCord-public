using System;
using System.Collections.Generic;
namespace WFAS.Geometry
{
    // Broad phase only. Cell order and insertion order are preserved.
    public sealed class SpatialGrid2D<T>
    {
        readonly double cell;
        const long MaxCellsPerRange=1000000;
        const long MaxReferences=10000000;
        long references;
        public int CellCount=>cells.Count;
        public long ReferenceCount=>references;
        readonly Dictionary<(long,long),List<T>> cells=new Dictionary<(long,long),List<T>>();
        public SpatialGrid2D(double cell)
        {
            if(double.IsNaN(cell)||double.IsInfinity(cell)||cell<=0)throw new ArgumentOutOfRangeException(nameof(cell));
            this.cell=cell;
        }
        long Index(double v)=>checked((long)Math.Floor(v/cell));
        long Count(long x0,long x1,long y0,long y1)
        {
            decimal nx=(decimal)x1-x0+1, ny=(decimal)y1-y0+1;
            if(nx>MaxCellsPerRange || ny>MaxCellsPerRange || nx*ny>MaxCellsPerRange)
                throw new InvalidOperationException("Spatial grid range exceeds safety limit; narrow the check area.");
            return (long)(nx*ny);
        }
        public IEnumerable<(long,long)> Keys(Bounds3 b)
        {
            long x0=Index(b.Min.X),x1=Index(b.Max.X),y0=Index(b.Min.Y),y1=Index(b.Max.Y);
            Count(x0,x1,y0,y1);
            for(long x=x0;;x++)
            {
                for(long y=y0;;y++){yield return (x,y);if(y==y1)break;}
                if(x==x1)break;
            }
        }
        public void Add(T item,Bounds3 bounds)
        {
            long count=Count(Index(bounds.Min.X),Index(bounds.Max.X),Index(bounds.Min.Y),Index(bounds.Max.Y));
            if(count>MaxReferences-references)throw new InvalidOperationException("Spatial grid reference budget exceeded; narrow the check area.");
            foreach(var key in Keys(bounds))
            {
                if(!cells.TryGetValue(key,out var list))cells[key]=list=new List<T>();
                list.Add(item);
                references++;
            }
        }
        public bool TryGetValue((long,long) key,out List<T> items)=>cells.TryGetValue(key,out items);
        public List<T> QueryPoint(double x,double y)=>cells.TryGetValue((Index(x),Index(y)),out var list)?list:new List<T>();
    }
}
