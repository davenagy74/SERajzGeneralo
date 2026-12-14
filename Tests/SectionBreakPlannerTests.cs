using System;
using System.Collections.Generic;
using SERajzGeneralo;

internal static class SectionBreakPlannerTests
{
    private static void Assert(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }

    private static SectionStationInterval I(double start, double end)
    {
        return new SectionStationInterval { Start = start, End = end };
    }

    private static void Main()
    {
        var merged = SectionBreakPlanner.FindProtectedIntervals(new[]
        {
            new[] { 0.20, 0.0, 0.0 }, new[] { 0.24, 0.0, 0.0 },
            new[] { 0.22, 0.1, 0.0 }, new[] { 0.26, 0.1, 0.0 },
            new[] { 0.30, 0.0, 0.0 }, new[] { 0.80, 0.0, 0.0 }
        }, p => p[0], 0.0, 1.0, 0.02);
        Assert(merged.Count == 1 && merged[0].Start <= 0.180001 && merged[0].End >= 0.279999,
            "Az egymáshoz közeli védett geometriai szakaszok egyesüljenek; a hosszirányú él ne tiltsa a köztes tartományt.");

        var noBreak = SectionBreakPlanner.Plan(0.0, 1.0, new[] { I(0.1, 0.9) }, 0.1, 0.2, 0.05, 0.008);
        Assert(noBreak.Count == 0, "Biztonságos szabad szakasz nélkül ne készüljön törés.");

        var oneBreak = SectionBreakPlanner.Plan(0.0, 100.0, new[] { I(0.0, 20.0), I(80.0, 100.0) },
            0.1, 5.0, 5.0, 0.008);
        Assert(oneBreak.Count == 1 && oneBreak[0].Start >= 20.0 && oneBreak[0].End <= 80.0,
            "Egy hosszú, szabad szakaszban egy nézettörés készüljön.");

        var multiple = SectionBreakPlanner.Plan(0.0, 100.0,
            new[] { I(0.0, 10.0), I(20.0, 40.0), I(60.0, 80.0), I(90.0, 100.0) },
            0.1, 7.0, 5.0, 0.008);
        Assert(multiple.Count == 2, "A szükséges eltávolítás több, egymástól elkülönülő biztonságos szakasz között oszoljon meg.");
        Assert(multiple[0].End <= 20.0 && multiple[1].Start >= 40.0,
            "A többes törések ne keresztezzék a védett geometriát.");

        var choice = SectionBreakPlanner.ChooseScale(0.0, 3.0, new[] { I(0.0, 0.2), I(2.8, 3.0) },
            0.1, 0.2, false, 0.297, 0.210, false, new[] { 0.2, 0.1, 0.05 }, 0.008, 0.025);
        Assert(choice != null && choice.Scale == 0.2 && choice.Breaks.Count == 1,
            "A törés nélküli kisebb lépték helyett a legnagyobb, biztonságos töréssel elférő léptéket válassza.");

        choice = SectionBreakPlanner.ChooseScale(0.0, 4.0, new[] { I(0.0, 4.0) },
            0.1, 0.2, false, 0.297, 0.210, false, new[] { 0.2, 0.1, 0.05 }, 0.008, 0.025);
        Assert(choice != null && choice.Scale == 0.05 && choice.Breaks.Count == 0 && choice.UnbrokenFallback,
            "Ha nincs biztonságos törés, a legkisebb elférő teljes nézet maradjon törés nélkül.");
    }
}
