using System;
using System.Collections.Generic;
using System.Linq;

namespace SERajzGeneralo
{
    internal static class PlateDimensionLayout
    {
        internal const double InsideOffset = 0.008;
        internal const double OutsideOffset = 0.015;

        internal static double OverallPosition(double contourMinimum, bool hasHoleChain)
        {
            return contourMinimum - (hasHoleChain ? OutsideOffset : InsideOffset);
        }

        internal static double TrackForPosition(double target, double firstTrack, double firstPosition,
            double secondTrack, double secondPosition)
        {
            double movement = secondPosition - firstPosition;
            if (Math.Abs(movement) < 1e-8)
                throw new InvalidOperationException("A Solid Edge méretvonala nem mozdult a próbaeltolásra.");
            return secondTrack + (target - secondPosition) * (secondTrack - firstTrack) / movement;
        }

        internal static double[] BuildDimensionChainCoordinates(double edgeStart, double edgeEnd,
            IEnumerable<double> holeCoordinates, double tolerance)
        {
            if (holeCoordinates == null || edgeEnd <= edgeStart || tolerance < 0)
                return new[] { edgeStart, edgeEnd };

            var inner = holeCoordinates.Where(value => value > edgeStart + tolerance && value < edgeEnd - tolerance)
                .OrderBy(value => value).ToList();
            var result = new List<double> { edgeStart };
            foreach (double value in inner)
            {
                if (Math.Abs(value - result[result.Count - 1]) > tolerance)
                    result.Add(value);
            }
            result.Add(edgeEnd);
            return result.ToArray();
        }
    }
}
