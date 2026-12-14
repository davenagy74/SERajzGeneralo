using System;
using System.Collections.Generic;

namespace SERajzGeneralo
{
    internal sealed class SectionGeometryResult
    {
        public int VerticalCrossAxisIndex { get; set; }
        public bool OrientationIsCertain { get; set; }
        public bool RequiresTopView { get; set; }
        public double HeightMm { get; set; }
        public double WidthMm { get; set; }
        public double[] LongitudinalAxis { get; set; }
        public double[] VerticalAxis { get; set; }
        public double[] WidthAxis { get; set; }
        public int RotationDegrees { get; set; }
        public double MinStation { get; set; }
        public double MaxStation { get; set; }
        public double[] LongitudinalStartPoint { get; set; }
        public double[] LongitudinalEndPoint { get; set; }
        public bool BreakAnalysisReliable { get; set; }
        public List<SectionStationInterval> ProtectedStationIntervals { get; set; } = new List<SectionStationInterval>();
    }

    internal sealed class SectionStationInterval
    {
        public double Start { get; set; }
        public double End { get; set; }
    }

    internal static class SectionGeometryAnalysis
    {
        // For common rolled profiles, the upright direction has less longitudinal
        // planar-face area normal to it than the flange-width direction.
        public static int SelectVerticalAxis(double axisASupportArea, double axisBSupportArea,
            double[] axisA, double[] axisB, out bool isCertain)
        {
            double larger = Math.Max(axisASupportArea, axisBSupportArea);
            double smaller = Math.Min(axisASupportArea, axisBSupportArea);
            isCertain = larger > 1e-9 && smaller / larger < 0.95;
            if (isCertain) return axisASupportArea <= axisBSupportArea ? 0 : 1;

            // Symmetric sections need a repeatable upright direction. Prefer world Z,
            // then world Y, then X when the geometric face support cannot decide.
            double scoreA = VerticalPreference(axisA);
            double scoreB = VerticalPreference(axisB);
            return scoreA >= scoreB ? 0 : 1;
        }

        private static double VerticalPreference(double[] axis)
        {
            if (axis == null || axis.Length < 3) return double.NegativeInfinity;
            return Math.Abs(axis[2]) * 100.0 + Math.Abs(axis[1]) * 10.0 + Math.Abs(axis[0]);
        }

        public static bool RequiresQuarterTurn(double[] uprightAxis, double[] pageHorizontal, double[] pageVertical)
        {
            if (uprightAxis == null || pageHorizontal == null || pageVertical == null)
                throw new ArgumentNullException("A nézet- és állótengelyek megadása kötelező.");
            return Math.Abs(Dot(uprightAxis, pageHorizontal)) > Math.Abs(Dot(uprightAxis, pageVertical));
        }

        public static int SelectLongitudinalViewIndex(double mainSpan, double foldedSpan, double expectedLength)
        {
            if (expectedLength <= 0.0) return -1;
            double tolerance = Math.Max(0.002, expectedLength * 0.10);
            double mainDifference = Math.Abs(mainSpan - expectedLength);
            double foldedDifference = Math.Abs(foldedSpan - expectedLength);
            bool mainMatches = mainDifference <= tolerance;
            bool foldedMatches = foldedDifference <= tolerance;
            if (!mainMatches && !foldedMatches) return -1;
            return foldedMatches && (!mainMatches || foldedDifference < mainDifference) ? 1 : 0;
        }

        public static int SelectProjectedExtremePoint(IReadOnlyList<double[]> points, bool primaryIsY, bool minimum)
        {
            if (points == null || points.Count == 0) return -1;
            const double coordinateTolerance = 0.00002;
            int bestIndex = 0;
            for (int i = 1; i < points.Count; i++)
            {
                double primary = points[i][primaryIsY ? 1 : 0];
                double bestPrimary = points[bestIndex][primaryIsY ? 1 : 0];
                bool moreExtreme = minimum ? primary < bestPrimary - coordinateTolerance : primary > bestPrimary + coordinateTolerance;
                bool tied = Math.Abs(primary - bestPrimary) <= coordinateTolerance;
                double secondary = points[i][primaryIsY ? 0 : 1];
                double bestSecondary = points[bestIndex][primaryIsY ? 0 : 1];
                if (moreExtreme || (tied && secondary < bestSecondary - coordinateTolerance))
                    bestIndex = i;
            }
            return bestIndex;
        }

        public static bool HasInteriorNonLongitudinalEdges(IEnumerable<double[]> endpointPairs,
            Func<double[], double> station, double minStation, double maxStation, double tolerance)
        {
            if (endpointPairs == null || station == null || maxStation <= minStation) return false;
            double span = maxStation - minStation;
            double endMargin = Math.Max(tolerance, span * 0.005);
            double nonLongitudinalLimit = Math.Max(tolerance, span * 0.10);
            var points = new List<double[]>();
            foreach (double[] point in endpointPairs)
            {
                if (point != null && point.Length >= 3) points.Add(point);
            }

            for (int i = 0; i + 1 < points.Count; i += 2)
            {
                double first = station(points[i]);
                double second = station(points[i + 1]);
                bool bothInterior = first > minStation + endMargin && first < maxStation - endMargin &&
                    second > minStation + endMargin && second < maxStation - endMargin;
                // Edges belonging to the constant cross-section run along the
                // extrusion axis. An interior edge with no meaningful station
                // change indicates a cut, hole boundary, or section change.
                if (bothInterior && Math.Abs(second - first) <= nonLongitudinalLimit)
                    return true;
            }
            return false;
        }

        private static double Dot(double[] first, double[] second) =>
            first[0] * second[0] + first[1] * second[1] + first[2] * second[2];

    }
}
