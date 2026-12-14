using System;
using System.Linq;

namespace SERajzGeneralo
{
    internal static class PlateDimensionLayoutTests
    {
        private static void Equal(string expected, double[] actual, string label)
        {
            string values = string.Join("-", actual.Zip(actual.Skip(1), (a, b) => Math.Round(b - a, 3)));
            if (!string.Equals(expected, values, StringComparison.Ordinal))
                throw new Exception(label + ": várt " + expected + ", kapott " + values + ".");
        }

        private static void Main()
        {
            CheckNear(0.085, PlateDimensionLayout.OverallPosition(0.1, true));
            CheckNear(0.092, PlateDimensionLayout.OverallPosition(0.1, false));
            CheckNear(-0.028, PlateDimensionLayout.TrackForPosition(0.092, 0.0, 0.12, 0.008, 0.128));
            CheckNear(0.056, PlateDimensionLayout.TrackForPosition(0.092, 0.0, 0.12, 0.008, 0.116));
            Equal("14-72-14", PlateDimensionLayout.BuildDimensionChainCoordinates(0, 100,
                new[] { 14.0, 86.0 }, 0.02), "Szimmetrikus vízszintes méretlánc");
            Equal("22-22", PlateDimensionLayout.BuildDimensionChainCoordinates(0, 44,
                new[] { 22.0, 22.0 }, 0.02), "Azonos függőleges furatkoordináták");
            Equal("23-112-45", PlateDimensionLayout.BuildDimensionChainCoordinates(0, 180,
                new[] { 23.0, 135.0, 23.00001, 135.00001 }, 0.02), "Aszimmetrikus vízszintes méretlánc");
            Equal("18-84-18", PlateDimensionLayout.BuildDimensionChainCoordinates(0, 120,
                new[] { 18.0, 102.0, 18.00001, 102.00001 }, 0.02), "Függőleges koordináták egyesítése");
            Equal("24-53-53-24", PlateDimensionLayout.BuildDimensionChainCoordinates(0, 154,
                new[] { 24.0, 77.0, 130.0, 24.00001, 77.00001, 130.00001 }, 0.02), "Három vízszintes állomás");
            Equal("16-76-16", PlateDimensionLayout.BuildDimensionChainCoordinates(0, 108,
                new[] { 16.0, 92.0, 16.00001, 92.00001 }, 0.02), "Két függőleges állomás");
            Equal("24-53-53-24", PlateDimensionLayout.BuildDimensionChainCoordinates(0, 154,
                new[] { -5.0, 24.0, 77.0, 130.0, 185.0 }, 0.02), "Határon kívüli körök kihagyása");
            Console.WriteLine("PlateDimensionLayoutTests: OK");
        }

        private static void CheckNear(double expected, double actual)
        {
            if (Math.Abs(expected - actual) > 1e-9)
                throw new Exception($"Rajzlap-pozíció vagy eltolás: várt {expected}, kapott {actual}.");
        }
    }
}
