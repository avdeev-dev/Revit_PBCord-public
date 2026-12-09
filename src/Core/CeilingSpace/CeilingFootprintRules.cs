using System.Linq;
using System;
using System.Collections.Generic;

namespace PBCord
{
    /// <summary>Resolve the configured view range without treating zero offsets as missing values.</summary>
    internal static class CeilingMepRangeRules
    {
        internal static (double MinZ, double MaxZ) Resolve(double? bottom, double? top, double? depth,
            bool reflectedCeiling, double fallbackMin, double fallbackMax)
        {
            double min = reflectedCeiling ? (bottom ?? fallbackMin)
                : (bottom.HasValue && depth.HasValue ? Math.Min(bottom.Value, depth.Value) : (depth ?? bottom ?? fallbackMin));
            double max = reflectedCeiling && depth.HasValue
                ? (top.HasValue ? Math.Max(top.Value, depth.Value) : depth.Value)
                : (top ?? fallbackMax);
            if (double.IsNaN(min) || double.IsInfinity(min) || double.IsNaN(max) || double.IsInfinity(max) || min > max)
                throw new InvalidOperationException("Invalid MEP view range.");
            return (min, max);
        }

        internal static bool Intersects(double elementMin, double elementMax, double min, double max) =>
            elementMax >= elementMin && elementMax >= min && elementMin <= max;
    }

    /// <summary>Pure policy for deciding whether a modeled ceiling has a trustworthy plan projection.</summary>
    internal static class CeilingFootprintRules
    {
        internal const double HorizontalNormalZThreshold = 0.9999;

        internal static bool IsHorizontalFace(double normalZ) =>
            !double.IsNaN(normalZ) && !double.IsInfinity(normalZ) &&
            Math.Abs(normalZ) >= HorizontalNormalZThreshold;

        internal static bool IsUndersideFace(double normalZ) =>
            !double.IsNaN(normalZ) && !double.IsInfinity(normalZ) &&
            normalZ <= -HorizontalNormalZThreshold;

        internal static bool IsTopFace(double normalZ) =>
            !double.IsNaN(normalZ) && !double.IsInfinity(normalZ) &&
            normalZ >= HorizontalNormalZThreshold;

        internal static bool ShouldUseLowestHorizontalFallback(bool hasVolume,int horizontalFaceCount,int undersideFaceCount) =>
            !hasVolume && horizontalFaceCount > 0 && undersideFaceCount == 0;

        internal static bool IsBelowUnderside(double elementMaxZ,double undersideZ,double tolerance) =>
            !double.IsNaN(elementMaxZ) && !double.IsNaN(undersideZ) &&
            !double.IsInfinity(elementMaxZ) && !double.IsInfinity(undersideZ) &&
            elementMaxZ < undersideZ - Math.Max(0,tolerance);

        internal static bool TouchesUnderside(double elementMinZ,double elementMaxZ,double undersideZ,double tolerance) =>
            !double.IsNaN(elementMinZ) && !double.IsNaN(elementMaxZ) && !double.IsNaN(undersideZ) &&
            !double.IsInfinity(elementMinZ) && !double.IsInfinity(elementMaxZ) && !double.IsInfinity(undersideZ) &&
            elementMinZ <= undersideZ + Math.Max(0,tolerance) &&
            elementMaxZ >= undersideZ - Math.Max(0,tolerance);

        /// <summary>
        /// True when any positive-volume portion of an element enters the user-configured zone
        /// above the actual ceiling top face. The element may also cross the ceiling or extend below it.
        /// </summary>
        internal static bool IntersectsAboveClearance(double elementMinZ,double elementMaxZ,double ceilingTopZ,double gap,double tolerance)
        {
            if(double.IsNaN(elementMinZ)||double.IsNaN(elementMaxZ)||double.IsNaN(ceilingTopZ)||double.IsNaN(gap)||double.IsNaN(tolerance)||
               double.IsInfinity(elementMinZ)||double.IsInfinity(elementMaxZ)||double.IsInfinity(ceilingTopZ)||double.IsInfinity(gap)||double.IsInfinity(tolerance)||
               elementMinZ>elementMaxZ)return false;
            double zoneMin=ceilingTopZ+Math.Max(0,tolerance);
            double zoneMax=ceilingTopZ+Math.Max(0,gap);
            return !double.IsNaN(zoneMin)&&!double.IsNaN(zoneMax)&&!double.IsInfinity(zoneMin)&&!double.IsInfinity(zoneMax)&&
                   zoneMax>zoneMin+1e-9&&elementMaxZ>zoneMin&&elementMinZ<zoneMax;
        }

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

        internal static bool ShouldClearOldResults(bool deleteOld, bool useRoomFilter) =>
            deleteOld && !useRoomFilter;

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

    /// <summary>Geometry collection and broad-phase recovery policies for modeled ceilings.</summary>
    internal static class CeilingGeometryRules
    {
        internal static bool ShouldKeepSolid(bool hasFaces, bool hasVolume, bool allowSurfaceGeometry) =>
            hasFaces && (hasVolume || allowSurfaceGeometry);

        internal const int GeometryFallbackCandidateLimit = 5000;

        internal static bool ShouldUseGeometryFallback(int indexedCandidates, int candidatePoolCount) =>
            indexedCandidates == 0 && candidatePoolCount > 0 &&
            candidatePoolCount <= GeometryFallbackCandidateLimit;
    }

    /// <summary>Category policy for nested family geometry inside a selected parent family.</summary>
    internal static class NestedFamilyGeometryRules
    {
        internal static bool ShouldExclude(long? categoryId, ICollection<long> excludedCategoryIds) =>
            categoryId.HasValue && excludedCategoryIds != null && excludedCategoryIds.Contains(categoryId.Value);
    }

    /// <summary>Pure vertical-distance rules for optional text-note metrics.</summary>
    internal static class CeilingLabelRules
    {
        static bool Finite(double value) => !double.IsNaN(value) && !double.IsInfinity(value);
        internal static double? HeightAboveBase(double baseZ, double elementBottomZ, double tolerance)
        {
            if (!Finite(baseZ) || !Finite(elementBottomZ)) return null;
            double height = elementBottomZ - baseZ;
            if (height < -Math.Max(0, tolerance)) return null;
            return Math.Max(0, height);
        }
        internal static int NearestFloorCandidateIndex(IList<(double ElementBottomZ, double FloorTopZ)> candidates, double tolerance)
        {
            if (candidates == null) return -1;
            int best = -1;
            double bestGap = double.PositiveInfinity;
            double allowedBelow = Math.Max(0, tolerance);
            for (int i = 0; i < candidates.Count; i++)
            {
                double elementZ = candidates[i].ElementBottomZ;
                double floorZ = candidates[i].FloorTopZ;
                if (!Finite(elementZ) || !Finite(floorZ)) continue;
                double gap = elementZ - floorZ;
                if (gap < -allowedBelow) continue;
                gap = Math.Max(0, gap);
                if (gap < bestGap) { bestGap = gap; best = i; }
            }
            return best;
        }
        internal static double? SignedCeilingGap(double ceilingTopZ, double elementBottomZ) =>
            Finite(ceilingTopZ) && Finite(elementBottomZ) ? elementBottomZ - ceilingTopZ : (double?)null;
    }

    /// <summary>Safe defaults and migration policy for the optional AR floor scope.</summary>
    internal static class FloorScopeRules
    {
        internal static bool IsConfigured(bool hasModel, bool hasCategory, bool hasWorkset) =>
            hasModel && hasCategory && hasWorkset;

        internal static bool RequiresFloorConfiguration(int heightFrom) => heightFrom > 0;

        internal static bool ShouldDisableOptionalExclusion(bool excludeFloorGeometry, int heightFrom, bool configured) =>
            excludeFloorGeometry && heightFrom == 0 && !configured;

        // Workset index 0 is the explicit "all worksets" option. A stale saved name must
        // never turn an otherwise valid optional floor scope into an unlaunchable dialog.
        internal static int ResolveWorksetIndex(int preferredIndex, int itemCount) =>
            itemCount <= 0 ? -1 :
            preferredIndex >= 0 && preferredIndex < itemCount ? preferredIndex : 0;
    }

    /// <summary>Exact XY intersection between a Plan Region polygon and an element's host-space AABB.</summary>
    internal static class PlanRegionScopeRules
    {
        const double Epsilon = 1e-9;

        internal static bool AllowsOutsideParentRange(bool allowPlanRegionScope, bool intersectsPlanRegion) =>
            allowPlanRegionScope && intersectsPlanRegion;

        static double Cross((double X, double Y) a, (double X, double Y) b, (double X, double Y) c) =>
            (b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X);

        static bool OnSegment((double X, double Y) p, (double X, double Y) a, (double X, double Y) b) =>
            Math.Abs(Cross(a, b, p)) <= Epsilon &&
            p.X >= Math.Min(a.X, b.X) - Epsilon && p.X <= Math.Max(a.X, b.X) + Epsilon &&
            p.Y >= Math.Min(a.Y, b.Y) - Epsilon && p.Y <= Math.Max(a.Y, b.Y) + Epsilon;

        static bool SegmentsIntersect((double X, double Y) a, (double X, double Y) b,
                                      (double X, double Y) c, (double X, double Y) d)
        {
            double abC = Cross(a, b, c), abD = Cross(a, b, d);
            double cdA = Cross(c, d, a), cdB = Cross(c, d, b);
            if (((abC > Epsilon && abD < -Epsilon) || (abC < -Epsilon && abD > Epsilon)) &&
                ((cdA > Epsilon && cdB < -Epsilon) || (cdA < -Epsilon && cdB > Epsilon)))
                return true;
            return (Math.Abs(abC) <= Epsilon && OnSegment(c, a, b)) ||
                   (Math.Abs(abD) <= Epsilon && OnSegment(d, a, b)) ||
                   (Math.Abs(cdA) <= Epsilon && OnSegment(a, c, d)) ||
                   (Math.Abs(cdB) <= Epsilon && OnSegment(b, c, d));
        }

        static bool PointInside((double X, double Y) point, IList<(double X, double Y)> polygon)
        {
            bool inside = false;
            for (int i = 0, j = polygon.Count - 1; i < polygon.Count; j = i++)
            {
                var a = polygon[j];
                var b = polygon[i];
                if (OnSegment(point, a, b)) return true;
                bool crosses = (a.Y > point.Y) != (b.Y > point.Y);
                if (crosses)
                {
                    double x = a.X + (point.Y - a.Y) * (b.X - a.X) / (b.Y - a.Y);
                    if (point.X < x) inside = !inside;
                }
            }
            return inside;
        }

        internal static bool IntersectsBox(IList<(double X, double Y)> polygon,
                                           double minX, double minY, double maxX, double maxY)
        {
            if (polygon == null || polygon.Count < 3 || minX > maxX || minY > maxY) return false;

            double polyMinX = polygon.Min(p => p.X), polyMaxX = polygon.Max(p => p.X);
            double polyMinY = polygon.Min(p => p.Y), polyMaxY = polygon.Max(p => p.Y);
            if (polyMaxX < minX - Epsilon || polyMinX > maxX + Epsilon ||
                polyMaxY < minY - Epsilon || polyMinY > maxY + Epsilon) return false;

            var corners = new[]
            {
                (X: minX, Y: minY), (X: maxX, Y: minY),
                (X: maxX, Y: maxY), (X: minX, Y: maxY)
            };
            if (corners.Any(point => PointInside(point, polygon))) return true;
            if (polygon.Any(point =>
                point.X >= minX - Epsilon && point.X <= maxX + Epsilon &&
                point.Y >= minY - Epsilon && point.Y <= maxY + Epsilon)) return true;

            for (int i = 0; i < polygon.Count; i++)
            {
                var a = polygon[i];
                var b = polygon[(i + 1) % polygon.Count];
                for (int edge = 0; edge < 4; edge++)
                    if (SegmentsIntersect(a, b, corners[edge], corners[(edge + 1) % 4])) return true;
            }
            return false;
        }
    }

}
