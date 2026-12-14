using System;
using System.IO;
using SERajzGeneralo;

internal static class AssemblyReportCacheTests
{
    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException(message);
    }

    private static void Main()
    {
        string directory = Path.Combine(Path.GetTempPath(), "SERajzGeneraloCacheTest_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            string asm = Path.Combine(directory, "Main.asm");
            string par = Path.Combine(directory, "Part.par");
            File.WriteAllText(asm, "asm");
            File.WriteAllText(par, "par");
            var report = AssemblyReport.Create(new AssemblyOccurrence(asm,
                new[] { new AssemblyOccurrence(par) }), new[] { "teszt diagnosztika" });
            string expectedCache = Path.Combine(directory, "Main_Gyártmánykimutatás.json");
            Require(AssemblyReportCache.GetCachePath(asm) == expectedCache, "A JSON fájlnév vagy célmappa eltér.");
            var log = new System.Collections.Generic.List<string>();
            AssemblyReportCache.SaveSuccessfulReport(asm, report, log.Add);
            Require(File.Exists(expectedCache), "A JSON gyorsítótár nem a fő ASM mappájába mentődött.");
            Require(log.Exists(line => line.Contains(expectedCache)), "A mentési napló nem tartalmazza a JSON teljes útvonalát.");

            Require(AssemblyReportCache.TryLoad(asm, out AssemblyReport loaded, out AssemblyReportCacheInfo info),
                "A mentett jelentés nem tölthető vissza.");
            Require(loaded.UnassignedParts.TryGetValue(AssemblyOccurrence.NormalizePath(par), out long count) && count == 1,
                "A gyorsítótárból visszaállított fő összeállítási darabszám eltér.");
            Require(loaded.DiagnosticWarnings.Count == 1 && loaded.DiagnosticWarnings[0] == "teszt diagnosztika",
                "A gyorsítótárból visszaállított diagnosztika hiányzik.");
            Require(info.ChangedFiles.Length == 0, "A változatlan ASM/alkatrész fájlokat módosultnak jelzi.");

            File.AppendAllText(par, "changed");
            Require(AssemblyReportCache.TryLoad(asm, out _, out info), "A cache nem tölthető vissza változás után.");
            Require(Array.Exists(info.ChangedFiles, path => string.Equals(path, par, StringComparison.OrdinalIgnoreCase)),
                "A módosult alkatrészfájlt nem jelzi a cache.");
            Require(!AssemblyReportCache.TryLoad(Path.Combine(directory, "Other.asm"), out _, out _),
                "Másik fő ASM-hez nem utasította el a cache-t.");
            File.WriteAllText(expectedCache, "{ hibás JSON");
            Require(!AssemblyReportCache.TryLoad(asm, out _, out _), "A hibás JSON cache-t érvényesnek fogadta el.");
            Console.WriteLine("AssemblyReportCacheTests: OK");
        }
        finally
        {
            try { Directory.Delete(directory, true); } catch { }
        }
    }
}
