using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Xml;

namespace SERajzGeneralo
{
    [DataContract]
    internal sealed class AssemblyReportCacheInfo
    {
        [DataMember] public string MainAssemblyPath { get; set; }
        [DataMember] public DateTime QueriedAtUtc { get; set; }
        [DataMember] public string[] ChangedFiles { get; set; }
        [DataMember] public string CachePath { get; set; }
    }

    [DataContract]
    internal sealed class AssemblyReportCacheFile
    {
        [DataMember] public int Version { get; set; }
        [DataMember] public string MainAssemblyPath { get; set; }
        [DataMember] public DateTime QueriedAtUtc { get; set; }
        [DataMember] public AssemblyReportCacheNode Root { get; set; }
        [DataMember] public string[] Warnings { get; set; }
        [DataMember] public AssemblyReportFileStamp[] Dependencies { get; set; }
    }

    [DataContract]
    internal sealed class AssemblyReportCacheNode
    {
        [DataMember] public string Path { get; set; }
        [DataMember] public AssemblyReportCacheNode[] Children { get; set; }
    }

    [DataContract]
    internal sealed class AssemblyReportFileStamp
    {
        [DataMember] public string Path { get; set; }
        [DataMember] public long Length { get; set; }
        [DataMember] public long LastWriteUtcTicks { get; set; }
    }

    internal static class AssemblyReportCache
    {
        private const int CacheVersion = 1;

        internal static AssemblyReport ReadOrQuery(SolidEdgeFramework.Application application, string mainAssemblyPath,
            Func<AssemblyReportCacheInfo, bool> useSavedReport, Action<string> log)
        {
            string path = AssemblyOccurrence.NormalizePath(mainAssemblyPath);
            string cachePath = GetCachePath(path);
            log?.Invoke("Gyártmánykimutatás JSON gyorsítótár keresése: " + cachePath);
            AssemblyReportCacheFile cache;
            AssemblyReport cachedReport;
            if (TryRead(path, out cache, out cachedReport, out string cacheError))
            {
                log?.Invoke("Gyártmánykimutatás JSON gyorsítótár betöltve: " + cachePath);
                string[] changed = FindChangedDependencies(cache);
                var info = new AssemblyReportCacheInfo
                {
                    MainAssemblyPath = path,
                    QueriedAtUtc = cache.QueriedAtUtc,
                    ChangedFiles = changed,
                    CachePath = cachePath
                };
                if (useSavedReport != null && useSavedReport(info))
                {
                    log?.Invoke($"Gyártmánykimutatás: mentett adatok használata ({cache.QueriedAtUtc.ToLocalTime():yyyy-MM-dd HH:mm}).");
                    if (changed.Length > 0)
                        log?.Invoke("FIGYELMEZTETÉS – a tárolt lekérdezés óta módosult vagy hiányzik: " + string.Join(", ", changed));
                    return cachedReport;
                }
                log?.Invoke("Gyártmánykimutatás: friss ASM-bejárás indul; a korábbi sikeres mentés hiba esetén megmarad.");
            }
            else if (!string.IsNullOrWhiteSpace(cacheError))
            {
                log?.Invoke("A gyorsítótár nem használható (" + cachePath + "), friss bejárás következik: " + cacheError);
            }

            AssemblyReport report = AssemblyOccurrenceReader.Read(application, path);
            SaveSuccessfulReport(path, report, log);
            log?.Invoke("Gyártmánykimutatás: frissen bejárt ASM-adatok használata.");
            return report;
        }

        internal static bool TryLoad(string mainAssemblyPath, out AssemblyReport report, out AssemblyReportCacheInfo info)
        {
            report = null;
            info = null;
            string path = AssemblyOccurrence.NormalizePath(mainAssemblyPath);
            if (!TryRead(path, out AssemblyReportCacheFile cache, out AssemblyReport cached, out _))
                return false;
            report = cached;
            info = new AssemblyReportCacheInfo
            {
                MainAssemblyPath = path,
                QueriedAtUtc = cache.QueriedAtUtc,
                ChangedFiles = FindChangedDependencies(cache),
                CachePath = GetCachePath(path)
            };
            return true;
        }

        private static bool TryRead(string mainPath, out AssemblyReportCacheFile cache,
            out AssemblyReport report, out string error)
        {
            cache = null;
            report = null;
            error = null;
            string cachePath = GetCachePath(mainPath);
            if (!File.Exists(cachePath))
                return false;
            try
            {
                var serializer = new DataContractJsonSerializer(typeof(AssemblyReportCacheFile));
                using (FileStream stream = File.OpenRead(cachePath))
                    cache = (AssemblyReportCacheFile)serializer.ReadObject(stream);
                if (cache == null || cache.Version != CacheVersion ||
                    !string.Equals(AssemblyOccurrence.NormalizePath(cache.MainAssemblyPath), mainPath, StringComparison.OrdinalIgnoreCase) ||
                    cache.Root == null || !string.Equals(AssemblyOccurrence.NormalizePath(cache.Root.Path), mainPath, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("A mentés verziója vagy fő ASM-útvonala nem egyezik.");
                AssemblyOccurrence root = Restore(cache.Root);
                report = AssemblyReport.Create(root, cache.Warnings ?? Array.Empty<string>());
                return true;
            }
            catch (Exception ex) when (ex is IOException || ex is InvalidDataException || ex is SerializationException ||
                ex is ArgumentException || ex is InvalidOperationException || ex is XmlException)
            {
                error = ex.Message;
                cache = null;
                report = null;
                return false;
            }
        }

        internal static void SaveSuccessfulReport(string mainPath, AssemblyReport report, Action<string> log = null)
        {
            mainPath = AssemblyOccurrence.NormalizePath(mainPath);
            string cachePath = GetCachePath(mainPath);
            string tempPath = cachePath + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                var entry = new AssemblyReportCacheFile
                {
                    Version = CacheVersion,
                    MainAssemblyPath = mainPath,
                    QueriedAtUtc = DateTime.UtcNow,
                    Root = Capture(report.Root),
                    Warnings = report.DiagnosticWarnings.ToArray(),
                    Dependencies = EnumeratePaths(report.Root).Select(CaptureStamp).ToArray()
                };
                var serializer = new DataContractJsonSerializer(typeof(AssemblyReportCacheFile));
                using (FileStream stream = File.Create(tempPath))
                    serializer.WriteObject(stream, entry);
                if (File.Exists(cachePath))
                    File.Replace(tempPath, cachePath, null);
                else
                    File.Move(tempPath, cachePath);
                log?.Invoke("Sikeres gyártmánykimutatás-mentés: " + cachePath);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is SerializationException)
            {
                log?.Invoke("A friss kimutatás elkészült, de a gyorsítótár mentése sikertelen: " + ex.Message);
            }
            finally
            {
                try { if (File.Exists(tempPath)) File.Delete(tempPath); }
                catch { }
            }
        }

        private static string[] FindChangedDependencies(AssemblyReportCacheFile cache)
        {
            var changed = new List<string>();
            foreach (AssemblyReportFileStamp stamp in cache.Dependencies ?? Array.Empty<AssemblyReportFileStamp>())
            {
                try
                {
                    var current = CaptureStamp(stamp.Path);
                    if (current.Length != stamp.Length || current.LastWriteUtcTicks != stamp.LastWriteUtcTicks)
                        changed.Add(stamp.Path);
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException)
                {
                    changed.Add(stamp.Path + " (nem ellenőrizhető)");
                }
            }
            return changed.ToArray();
        }

        private static AssemblyReportFileStamp CaptureStamp(string path)
        {
            var file = new FileInfo(path);
            if (!file.Exists)
                throw new FileNotFoundException("A gyorsítótár egyik függősége nem található.", path);
            return new AssemblyReportFileStamp
            {
                Path = AssemblyOccurrence.NormalizePath(path),
                Length = file.Length,
                LastWriteUtcTicks = file.LastWriteTimeUtc.Ticks
            };
        }

        private static IEnumerable<string> EnumeratePaths(AssemblyOccurrence root)
        {
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var pending = new Stack<AssemblyOccurrence>();
            pending.Push(root);
            while (pending.Count > 0)
            {
                AssemblyOccurrence current = pending.Pop();
                if (seen.Add(current.FilePath)) yield return current.FilePath;
                foreach (AssemblyOccurrence child in current.Children)
                    pending.Push(child);
            }
        }

        private static AssemblyReportCacheNode Capture(AssemblyOccurrence occurrence) => new AssemblyReportCacheNode
        {
            Path = occurrence.FilePath,
            Children = occurrence.Children.Select(Capture).ToArray()
        };

        private static AssemblyOccurrence Restore(AssemblyReportCacheNode node) => new AssemblyOccurrence(
            node.Path, (node.Children ?? Array.Empty<AssemblyReportCacheNode>()).Select(Restore).ToArray());

        internal static string GetCachePath(string mainPath) => Path.Combine(Path.GetDirectoryName(mainPath),
            Path.GetFileNameWithoutExtension(mainPath) + "_Gyártmánykimutatás.json");
    }
}
