using System;
using System.Collections.Generic;

namespace PBCord
{
    /// <summary>Pure policy for deciding whether a modeled ceiling has a trustworthy plan projection.</summary>
    internal static class CeilingFootprintRules
    {
        internal const double HorizontalNormalZThreshold = 0.9999;

        internal static bool IsHorizontalFace(double normalZ) =>
            !double.IsNaN(normalZ) && !double.IsInfinity(normalZ) &&
            Math.Abs(normalZ) >= HorizontalNormalZThreshold;

        internal static bool IsValidRectangle(double minX,double minY,double maxX,double maxY)
        {
            const double minimumExtent=1e-9;
            if(double.IsNaN(minX)||double.IsNaN(minY)||double.IsNaN(maxX)||double.IsNaN(maxY)||
               double.IsInfinity(minX)||double.IsInfinity(minY)||double.IsInfinity(maxX)||double.IsInfinity(maxY))
                return false;
            double width=maxX-minX,height=maxY-minY;
            return !double.IsInfinity(width)&&!double.IsInfinity(height)&&width>minimumExtent&&height>minimumExtent;
        }

        internal static bool ShouldAnalyze(bool hasUsableScopeSource,int footprintCount) =>
            hasUsableScopeSource && footprintCount > 0;

        internal static bool ShouldReplaceResults(int ceilingTargetCount) =>
            ceilingTargetCount > 0;

        internal static bool MatchesCategory(long? actualCategoryId, ICollection<long> expectedCategoryIds) =>
            actualCategoryId.HasValue && expectedCategoryIds != null &&
            expectedCategoryIds.Contains(actualCategoryId.Value);

        internal static double CoverageMinZ(double viewMinZ,double ceilingMinZ) =>
            Math.Min(viewMinZ,ceilingMinZ);

        internal static double CoverageMaxZ(double viewMaxZ,double ceilingMaxZ,double gap) =>
            Math.Max(viewMaxZ,ceilingMaxZ+Math.Max(0,gap));
    }
}
