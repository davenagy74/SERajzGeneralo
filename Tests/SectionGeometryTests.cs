using System;
using SERajzGeneralo;

internal static class SectionGeometryTests
{
    private static void Assert(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }

    private static double Station(double[] point) { return point[0]; }

    private static void Main()
    {
        bool certain;
        int vertical = SectionGeometryAnalysis.SelectVerticalAxis(20, 100,
            new[] { 0.0, 0.0, 1.0 }, new[] { 0.0, 1.0, 0.0 }, out certain);
        Assert(vertical == 0 && certain, "A kisebb hosszanti felülettámaszú tengely legyen az álló irány.");

        vertical = SectionGeometryAnalysis.SelectVerticalAxis(98, 100,
            new[] { 1.0, 0.0, 0.0 }, new[] { 0.0, 1.0, 0.0 }, out certain);
        Assert(vertical == 1 && !certain, "Hasonló felülettámasznál a stabil globális függőleges irányt válassza.");

        vertical = SectionGeometryAnalysis.SelectVerticalAxis(300, 360,
            new[] { 0.0, 0.0, 1.0 }, new[] { 0.0, 1.0, 0.0 }, out certain);
        Assert(vertical == 0 && certain, "A C-szelvény gerinciránya az eltérő felülettámasszal függőlegesként azonosítható.");

        vertical = SectionGeometryAnalysis.SelectVerticalAxis(100, 100,
            new[] { 0.0, 0.0, 1.0 }, new[] { 0.0, 1.0, 0.0 }, out certain);
        Assert(vertical == 0 && !certain, "Szimmetrikus szelvény stabilan a globális Z irányt válassza függőlegesnek.");

        bool quarterTurn = SectionGeometryAnalysis.RequiresQuarterTurn(
            new[] { 0.0, 1.0, 0.0 }, new[] { 1.0, 0.0, 0.0 }, new[] { 0.0, 1.0, 0.0 });
        Assert(!quarterTurn, "A már álló C-profil vetülete ne kapjon fölösleges 90 fokos forgatást.");
        quarterTurn = SectionGeometryAnalysis.RequiresQuarterTurn(
            new[] { 1.0, 0.0, 0.0 }, new[] { 1.0, 0.0, 0.0 }, new[] { 0.0, 1.0, 0.0 });
        Assert(quarterTurn, "A 90 fokkal elfektetett C-profil függőleges tengelye 90 fokos korrekciót kér.");

        int longitudinalView = SectionGeometryAnalysis.SelectLongitudinalViewIndex(0.05, 3.045, 3.045);
        Assert(longitudinalView == 1, "Felcserélt vetületi szerepnél a hossznézet az oldalnézetből legyen azonosítva.");
        longitudinalView = SectionGeometryAnalysis.SelectLongitudinalViewIndex(3.045, 0.05, 3.045);
        Assert(longitudinalView == 0, "Helyes vetületi szerepnél a főnézet maradjon a hossznézet.");

        var projectedPoints = new[]
        {
            new[] { 0.0, 0.18 }, new[] { 0.0, 0.0 },
            new[] { 0.091, 0.18 }, new[] { 0.091, 0.0 }
        };
        int leftLower = SectionGeometryAnalysis.SelectProjectedExtremePoint(projectedPoints, false, true);
        int rightLower = SectionGeometryAnalysis.SelectProjectedExtremePoint(projectedPoints, false, false);
        Assert(leftLower == 1 && rightLower == 3,
            "A keresztmetszeti szélességméret mindkét oldalon az alsó külső kontúrpontot válassza.");

        bool topRequired = SectionGeometryAnalysis.HasInteriorNonLongitudinalEdges(
            new[] { new[] { 0.1, 0.0, 0.0 }, new[] { 0.9, 0.0, 0.0 } },
            Station, 0.0, 1.0, 0.00001);
        Assert(!topRequired, "A hosszirányú, állandó profilél ne kérjen felülnézetet.");

        topRequired = SectionGeometryAnalysis.HasInteriorNonLongitudinalEdges(
            new[] { new[] { 0.5, 0.0, 0.0 }, new[] { 0.5, 0.02, 0.0 } },
            Station, 0.0, 1.0, 0.00001);
        Assert(topRequired, "A belső, nem hosszirányú geometriai részlet kérjen felülnézetet.");

        topRequired = SectionGeometryAnalysis.HasInteriorNonLongitudinalEdges(
            new[] { new[] { 0.0, 0.0, 0.0 }, new[] { 0.0, 0.02, 0.0 } },
            Station, 0.0, 1.0, 0.00001);
        Assert(!topRequired, "A keresztmetszeti végprofil élei ne kérjenek felülnézetet.");
    }
}
