using System;

namespace PBCord
{
    /// <summary>Pure geometry guards for projecting one complete room boundary loop.</summary>
    internal static class RoomBoundaryProjection
    {
        internal const double JoinToleranceFeet = 1e-6;

        internal static double CommonVerticalOffset(double sourceZ,double targetZ)
        {
            if(double.IsNaN(sourceZ)||double.IsInfinity(sourceZ)||double.IsNaN(targetZ)||double.IsInfinity(targetZ))
                throw new ArgumentOutOfRangeException("Room boundary elevation must be finite.");
            return targetZ-sourceZ;
        }

        internal static bool AreConnected(double ax,double ay,double az,double bx,double by,double bz,
            double offsetA,double offsetB)
        {
            double dx=ax-bx,dy=ay-by,dz=(az+offsetA)-(bz+offsetB);
            return dx*dx+dy*dy+dz*dz<=JoinToleranceFeet*JoinToleranceFeet;
        }
    }
}
