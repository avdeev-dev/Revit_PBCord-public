using System.Linq;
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

        internal static bool ShouldAnalyze(bool hasSolidGeometry,int footprintCount) =>
            hasSolidGeometry && footprintCount > 0;

        internal static bool ShouldReplaceResults(int ceilingTargetCount) =>
            ceilingTargetCount > 0;

        internal static bool MatchesCategory(long? actualCategoryId, ICollection<long> expectedCategoryIds) =>
            actualCategoryId.HasValue && expectedCategoryIds != null &&
            expectedCategoryIds.Contains(actualCategoryId.Value);

        internal static bool MatchesCategory(long? actualCategoryId, string actualCategoryName,
                                              long expectedCategoryId, string expectedCategoryName)
        {
            if (actualCategoryId.HasValue && actualCategoryId.Value == expectedCategoryId) return true;
            return !string.IsNullOrWhiteSpace(actualCategoryName) &&
                   !string.IsNullOrWhiteSpace(expectedCategoryName) &&
                   string.Equals(actualCategoryName.Trim(), expectedCategoryName.Trim(),
                       StringComparison.OrdinalIgnoreCase);
        }

        internal static double CoverageMinZ(double viewMinZ,double ceilingMinZ) =>
            Math.Min(viewMinZ,ceilingMinZ);

        internal static double CoverageMaxZ(double viewMaxZ,double ceilingMaxZ,double gap) =>
            Math.Max(viewMaxZ,ceilingMaxZ+Math.Max(0,gap));
    }
}
