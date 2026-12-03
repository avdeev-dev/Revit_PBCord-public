using System;
namespace WFAS.Geometry
{
    public struct Point3
    {
        public readonly double X, Y, Z;
        public Point3(double x, double y, double z)
        {
            if (!Finite(x) || !Finite(y) || !Finite(z)) throw new ArgumentException("Non-finite coordinate.");
            X=x; Y=y; Z=z;
        }
        private static bool Finite(double v) => !double.IsNaN(v) && !double.IsInfinity(v);
    }
    public struct Bounds3
    {
        public readonly Point3 Min, Max;
        public Bounds3(Point3 min, Point3 max)
        {
            if (min.X>max.X || min.Y>max.Y || min.Z>max.Z) throw new ArgumentException("Inverted bounds.");
            Min=min; Max=max;
        }
        public Bounds3 Transform(Func<Point3,Point3> transform)
        {
            if (transform==null) throw new ArgumentNullException(nameof(transform));
            var first=transform(Min);
            double x=first.X,y=first.Y,z=first.Z,X=x,Y=y,Z=z;
            for(int i=1;i<8;i++)
            {
                var p=transform(new Point3((i&1)==0?Min.X:Max.X,(i&2)==0?Min.Y:Max.Y,(i&4)==0?Min.Z:Max.Z));
                x=Math.Min(x,p.X); y=Math.Min(y,p.Y); z=Math.Min(z,p.Z);
                X=Math.Max(X,p.X); Y=Math.Max(Y,p.Y); Z=Math.Max(Z,p.Z);
            }
            return new Bounds3(new Point3(x,y,z),new Point3(X,Y,Z));
        }
        public bool Overlaps(Bounds3 other,double tolerance=0)
        {
            if(double.IsNaN(tolerance)||double.IsInfinity(tolerance)||tolerance<0) throw new ArgumentOutOfRangeException(nameof(tolerance));
            return Min.X<=other.Max.X+tolerance && Max.X>=other.Min.X-tolerance
                && Min.Y<=other.Max.Y+tolerance && Max.Y>=other.Min.Y-tolerance
                && Min.Z<=other.Max.Z+tolerance && Max.Z>=other.Min.Z-tolerance;
        }
    }
}
