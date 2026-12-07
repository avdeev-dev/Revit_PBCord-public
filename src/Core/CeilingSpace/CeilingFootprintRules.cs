using System;

namespace PBCord
{
    /// <summary>Pure policy for deciding whether a modeled ceiling has a trustworthy plan projection.</summary>
    internal static class CeilingFootprintRules
    {
        internal const double HorizontalNormalZThreshold = 0.9999;

        internal static bool IsHorizontalFace(double normalZ) =>
            !double.IsNaN(normalZ) && !double.IsInfinity(normalZ) &&
            Math.Abs(normalZ) >= HorizontalNormalZThreshold;

        internal static bool ShouldAnalyze(bool hasSolidGeometry,int footprintCount) =>
            hasSolidGeometry && footprintCount > 0;
    }
}
