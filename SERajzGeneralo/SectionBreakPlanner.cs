using System;
using System.Collections.Generic;
using System.Linq;

namespace SERajzGeneralo
{
    internal static class SectionBreakPlanner
    {
        internal sealed class ScaleChoice
        {
            public double Scale { get; set; }
            public double AvailableGroupWidth { get; set; }
            public bool UnbrokenFallback { get; set; }
            public List<SectionStationInterval> Breaks { get; set; } = new List<SectionStationInterval>();
        }

        public static ScaleChoice ChooseScale(double minStation, double maxStation,
            IEnumerable<SectionStationInterval> protectedIntervals, double sectionWidthMm,
            double sectionHeightMm, bool requiresTopView, double sheetWidth, double sheetHeight,
            bool reserveReportArea, double[] scales, double sheetGap, double minimumBreakLength)
        {
            double widthRatio = reserveReportArea ? 0.68 : 0.90;
            double widthMargin = reserveReportArea ? 0.018 : 0.030;
            double availableWidth = Math.Max(0.0, sheetWidth * widthRatio - widthMargin);
            double availableHeight = Math.Max(0.0, sheetHeight - 0.085);
            double crossWidth = sectionWidthMm / 1000.0;
            double crossHeight = sectionHeightMm / 1000.0;
            double topHeight = requiresTopView ? crossWidth : 0.0;
            double length = maxStation - minStation;
            bool unsafeBreakRejected = false;

            foreach (double scale in scales ?? new double[0])
            {
                if (scale <= 0.0 || (crossHeight + topHeight) * scale + 0.030 > availableHeight) continue;
                double availableMainLength = availableWidth - crossWidth * scale - 0.008;
                if (availableMainLength <= 0.0) continue;

                var breaks = length * scale <= availableMainLength
                    ? new List<SectionStationInterval>()
                    : Plan(minStation, maxStation, protectedIntervals, scale, availableMainLength,
                        minimumBreakLength, sheetGap);
                if (length * scale <= availableMainLength || breaks.Count > 0)
                    return new ScaleChoice { Scale = scale, AvailableGroupWidth = availableWidth,
                        Breaks = breaks, UnbrokenFallback = breaks.Count == 0 && unsafeBreakRejected };
                unsafeBreakRejected = true;
            }
            return null;
        }

        public static List<SectionStationInterval> FindProtectedIntervals(IEnumerable<double[]> endpointPairs,
            Func<double[], double> station, double minStation, double maxStation, double clearance)
        {
            var result = new List<SectionStationInterval>();
            if (endpointPairs == null || station == null || maxStation <= minStation) return result;

            double span = maxStation - minStation;
            double longitudinalThreshold = Math.Max(0.001, span * 0.10);
            var points = endpointPairs.Where(p => p != null && p.Length >= 3).ToList();
            for (int i = 0; i + 1 < points.Count; i += 2)
            {
                double first = station(points[i]);
                double second = station(points[i + 1]);
                if (Math.Abs(second - first) > longitudinalThreshold) continue;

                double start = Math.Max(minStation, Math.Min(first, second) - clearance);
                double end = Math.Min(maxStation, Math.Max(first, second) + clearance);
                result.Add(new SectionStationInterval { Start = start, End = end });
            }
            return MergeIntervals(result);
        }

        public static List<SectionStationInterval> Plan(double minStation, double maxStation,
            IEnumerable<SectionStationInterval> protectedIntervals, double scale,
            double availableViewLength, double minimumBreakLength, double sheetGap)
        {
            var selected = new List<SectionStationInterval>();
            double span = maxStation - minStation;
            if (span <= 0.0 || scale <= 0.0 || availableViewLength <= 0.0) return selected;

            double targetModelLength = availableViewLength / scale;
            double removeRemaining = span - targetModelLength + sheetGap / scale;
            if (removeRemaining <= Math.Max(minimumBreakLength, span * 0.03)) return selected;

            double endGuard = Math.Max(minimumBreakLength * 0.5, span * 0.01);
            var blocked = new List<SectionStationInterval>
            {
                new SectionStationInterval { Start = minStation, End = Math.Min(maxStation, minStation + endGuard) },
                new SectionStationInterval { Start = Math.Max(minStation, maxStation - endGuard), End = maxStation }
            };
            if (protectedIntervals != null) blocked.AddRange(protectedIntervals);

            List<SectionStationInterval> merged = MergeIntervals(blocked);
            var safe = new List<SectionStationInterval>();
            double cursor = minStation;
            foreach (SectionStationInterval interval in merged)
            {
                if (interval.Start - cursor >= minimumBreakLength)
                    safe.Add(new SectionStationInterval { Start = cursor, End = interval.Start });
                cursor = Math.Max(cursor, interval.End);
            }
            if (maxStation - cursor >= minimumBreakLength)
                safe.Add(new SectionStationInterval { Start = cursor, End = maxStation });

            foreach (SectionStationInterval region in safe.OrderByDescending(r => r.End - r.Start))
            {
                double length = Math.Min(removeRemaining, region.End - region.Start);
                if (length < minimumBreakLength) continue;
                double center = (region.Start + region.End) * 0.5;
                selected.Add(new SectionStationInterval
                {
                    Start = center - length * 0.5,
                    End = center + length * 0.5
                });
                removeRemaining -= length;
                if (removeRemaining <= Math.Max(minimumBreakLength * 0.25, span * 0.005)) break;
            }

            if (removeRemaining > Math.Max(minimumBreakLength * 0.25, span * 0.005))
                return new List<SectionStationInterval>();
            return selected.OrderBy(r => r.Start).ToList();
        }

        private static List<SectionStationInterval> MergeIntervals(IEnumerable<SectionStationInterval> intervals)
        {
            var sorted = intervals.Where(i => i != null && i.End >= i.Start)
                .OrderBy(i => i.Start).ToList();
            var merged = new List<SectionStationInterval>();
            foreach (SectionStationInterval interval in sorted)
            {
                if (merged.Count == 0 || interval.Start > merged[merged.Count - 1].End + 1e-9)
                    merged.Add(new SectionStationInterval { Start = interval.Start, End = interval.End });
                else
                    merged[merged.Count - 1].End = Math.Max(merged[merged.Count - 1].End, interval.End);
            }
            return merged;
        }
    }
}
