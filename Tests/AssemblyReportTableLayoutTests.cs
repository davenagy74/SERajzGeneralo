using System;
using System.IO;
using System.Linq;
using SERajzGeneralo;

internal static class AssemblyReportTableLayoutTests
{
    private static void Equal(string expected, string actual, string label)
    {
        if (!string.Equals(expected, actual, StringComparison.Ordinal))
            throw new InvalidOperationException(label + ": expected „" + expected + "”, actual „" + actual + "”.");
    }

    private static void Equal(int expected, int actual, string label)
    {
        if (expected != actual)
            throw new InvalidOperationException(label + ": expected „" + expected + "”, actual „" + actual + "”.");
    }

    private static void Equal(bool expected, bool actual, string label)
    {
        if (expected != actual)
            throw new InvalidOperationException(label + ": expected „" + expected + "”, actual „" + actual + "”.");
    }

    private static void Main()
    {
        var source = new[]
        {
            new AssemblyReportRow(Path.Combine(Path.GetTempPath(), "SyntheticProducts", "G03.asm"), 2, 1),
            new AssemblyReportRow(Path.Combine(Path.GetTempPath(), "SyntheticProducts", "G01.asm"), 3, 2),
            new AssemblyReportRow(Path.Combine(Path.GetTempPath(), "SyntheticProducts", "G04.asm"), 1, 4),
            new AssemblyReportRow(Path.Combine(Path.GetTempPath(), "SyntheticProducts", "G02.asm"), 5, 1)
        };

        var simpleSettings = new AssemblyReportTableSettings
        {
            Mode = DrawingReportMode.Simple,
            ColumnGroups = 2,
            MaxDataRows = 2
        };
        AssemblyReportTableLayout simple = AssemblyReportTableLayout.Create(source, 0, simpleSettings);
        Equal("GYÁRTMÁNY-\nLISTA", simple.Title, "kétsoros lista cím");
        double[] simpleWidths = simple.CalculateColumnWidths(0.0025);
        Equal(true, simpleWidths[0] >= "GYÁRTMÁNY-".Length * 0.0025 * 0.90 + 0.00125,
            "a lista oszlopa a cím első sorának teljes szélességét biztosítja");
        Equal(true, simpleWidths.All(width => width < 0.060), "az egyszerű lista a tényleges tartalomhoz keskenyedik");
        Equal("G01", simple.Rows[0][0], "első oszlop első sora");
        Equal("G02", simple.Rows[1][0], "első oszlop második sora");
        Equal("G03", simple.Rows[0][1], "második oszlop első sora");
        Equal("G04", simple.Rows[1][1], "második oszlop második sora");

        var detailedSettings = new AssemblyReportTableSettings
        {
            Mode = DrawingReportMode.Detailed,
            ColumnGroups = 2,
            MaxDataRows = 2
        };
        AssemblyReportTableLayout detailed = AssemblyReportTableLayout.Create(source.Take(3).ToArray(), 19, detailedSettings);
        Equal("GYÁRTMÁNYKIMUTATÁS", detailed.Title, "részletes cím");
        Equal("G01", detailed.Rows[0][0], "első csoport rendezése");
        Equal("G04", detailed.Rows[0][4], "második csoport a rendezett listát folytatja");
        Equal("Összesen", detailed.Rows[2][0], "egyetlen összesítő sor");
        Equal("19", detailed.Rows[2][7], "teljes összesítés");
        Equal("", detailed.Rows[1][4], "üres adatsor megmarad");
        Equal("Db./gyártmány", detailed.Headers[1], "alapértelmezett egysoros fejléc");
        Equal(true, detailed.Headers.All(header => !header.Contains("\n")), "minden részletes fejléc egysoros alapértelmezésben");
        double[] detailedWidths = detailed.CalculateColumnWidths(0.0025);
        Equal(true, detailedWidths[1] >= "Db./gyártmány".Length * 0.0025 * 0.90 + 0.00125 &&
            detailedWidths[2] >= "Gyártmány db.".Length * 0.0025 * 0.90 + 0.00125,
            "a részletes oszlopok teljes fejlécet tartalmazó szélességet kapnak");

        AssemblyReportTableLayout expandedSimple = AssemblyReportTableLayout.Create(source, 0,
            new AssemblyReportTableSettings { Mode = DrawingReportMode.Simple, ColumnGroups = 1, MaxDataRows = 3 });
        Equal(1, expandedSimple.ColumnCount, "a csoportszám marad");
        Equal(4, expandedSimple.Rows.Length, "a lista szükség esetén új adatsorokra bővül");
        Equal(1, expandedSimple.Warnings.Count, "a lista bővítése figyelmeztetést ad");
        Equal("G04", expandedSimple.Rows[3][0], "a bővítés egyetlen elemet sem hagy el");

        AssemblyReportTableLayout expandedDetailed = AssemblyReportTableLayout.Create(source, 19,
            new AssemblyReportTableSettings { Mode = DrawingReportMode.Detailed, ColumnGroups = 1, MaxDataRows = 3 });
        Equal(5, expandedDetailed.Rows.Length, "a részletes lista bővül és egyetlen összesítő sort tartalmaz");
        Equal("G03", expandedDetailed.Rows[2][0], "a bővített adatsorok megtartják a rendezést");
        Equal("Összesen", expandedDetailed.Rows[4][0], "egy összesítő sor a lista végén");
        Equal("19", expandedDetailed.Rows[4][3], "az összesítés a teljes listára vonatkozik");

        AssemblyReportTableLayout switched = AssemblyReportTableLayout.Create(source, 19, detailedSettings);
        Equal("G01", switched.Rows[0][0], "típusváltás után az adat megmarad");
        AssemblyReportTableLayout switchedToSimple = AssemblyReportTableLayout.Create(source, 19, simpleSettings);
        Equal("G01", switchedToSimple.Rows[0][0], "egyszerű típusra váltás megőrzi az első elemet");
        Equal(2, switchedToSimple.ColumnCount, "egyszerű típusnál csak gyártmányoszlopok készülnek");
        AssemblyReportTableLayout oneSimpleColumn = AssemblyReportTableLayout.Create(source.Take(1).ToArray(), 3,
            new AssemblyReportTableSettings { Mode = DrawingReportMode.Simple, ColumnGroups = 1, MaxDataRows = 3 });
        Equal(false, oneSimpleColumn.HasSameStructure(1, DrawingReportMode.Detailed),
            "egy oszlopos egyszerű lista nem téveszthető össze részletes táblázattal");
        Equal(true, oneSimpleColumn.HasSameStructure(1, DrawingReportMode.Simple),
            "azonos típusú és oszlopszámú frissítés megtartja a táblázatot");
        Console.WriteLine("AssemblyReportTableLayoutTests: OK");
    }
}
