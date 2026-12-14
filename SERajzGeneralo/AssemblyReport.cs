using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace SERajzGeneralo
{
    internal sealed class AssemblyOccurrence
    {
        internal AssemblyOccurrence(string path, IReadOnlyList<AssemblyOccurrence> children = null)
        {
            FilePath = NormalizePath(path);
            Children = children ?? Array.Empty<AssemblyOccurrence>();
        }

        internal string FilePath { get; }
        internal IReadOnlyList<AssemblyOccurrence> Children { get; }
        internal bool IsAssembly => HasExtension(FilePath, ".asm");
        internal bool IsPart => HasExtension(FilePath, ".par") || HasExtension(FilePath, ".psm");

        internal static bool HasExtension(string path, string extension)
        {
            return string.Equals(Path.GetExtension(path), extension, StringComparison.OrdinalIgnoreCase);
        }

        internal static string NormalizePath(string path)
        {
            if (string.IsNullOrWhiteSpace(path) || !Path.IsPathRooted(path))
                throw new ArgumentException("Teljes fájlútvonal szükséges.", nameof(path));
            string root = Path.GetPathRoot(path);
            if (root.Length < 3)
                throw new ArgumentException("Teljes fájlútvonal szükséges.", nameof(path));
            return Path.GetFullPath(path);
        }
    }

    internal sealed class AssemblyReportRow
    {
        internal AssemblyReportRow(string assemblyPath, long partsPerAssembly, long assemblyCount)
        {
            AssemblyPath = assemblyPath;
            AssemblyId = Path.GetFileNameWithoutExtension(assemblyPath);
            PartsPerAssembly = partsPerAssembly;
            AssemblyCount = assemblyCount;
            Total = checked(partsPerAssembly * assemblyCount);
        }

        internal string AssemblyId { get; }
        internal string AssemblyPath { get; }
        internal long PartsPerAssembly { get; }
        internal long AssemblyCount { get; }
        internal long Total { get; }
    }

    internal sealed class AssemblyReport
    {
        private static readonly StringComparer PathComparer = StringComparer.OrdinalIgnoreCase;
        private readonly Dictionary<string, List<AssemblyReportRow>> rowsByPart =
            new Dictionary<string, List<AssemblyReportRow>>(PathComparer);
        private readonly Dictionary<string, long> unassignedParts = new Dictionary<string, long>(PathComparer);
        private readonly Dictionary<string, long> productCounts = new Dictionary<string, long>(PathComparer);
        private readonly Dictionary<string, long> componentCounts = new Dictionary<string, long>(PathComparer);
        internal AssemblyOccurrence Root { get; private set; }
        internal IReadOnlyList<string> DiagnosticWarnings { get; private set; } = Array.Empty<string>();

        private sealed class Product
        {
            internal Product(Dictionary<string, long> children) { Children = children; }
            internal Dictionary<string, long> Children { get; }
            internal long Count { get; set; }
        }

        internal static AssemblyReport Create(AssemblyOccurrence root, IEnumerable<string> warnings = null)
        {
            if (!root.IsAssembly)
                throw new ArgumentException("A fő összeállításnak ASM fájlnak kell lennie.", nameof(root));

            var report = new AssemblyReport
            {
                Root = root,
                DiagnosticWarnings = Array.AsReadOnly(warnings?.ToArray() ?? Array.Empty<string>())
            };
            var products = new Dictionary<string, Product>(PathComparer);
            var branch = new HashSet<string>(PathComparer) { root.FilePath };
            foreach (AssemblyOccurrence child in root.Children)
            {
                if (child.IsPart)
                {
                    Increment(report.unassignedParts, child.FilePath);
                    Increment(report.componentCounts, child.FilePath);
                }
                else if (child.IsAssembly)
                    CountAssembly(child, products, branch, report.componentCounts);
            }

            foreach (var product in products.OrderBy(p => Path.GetFileNameWithoutExtension(p.Key), PathComparer)
                .ThenBy(p => p.Key, PathComparer))
            {
                var directParts = product.Value.Children.Where(child =>
                    AssemblyOccurrence.HasExtension(child.Key, ".par") ||
                    AssemblyOccurrence.HasExtension(child.Key, ".psm")).ToList();
                if (directParts.Count == 0)
                    continue;
                report.productCounts.Add(product.Key, product.Value.Count);
                foreach (var part in directParts)
                {
                    if (!report.rowsByPart.TryGetValue(part.Key, out List<AssemblyReportRow> rows))
                    {
                        rows = new List<AssemblyReportRow>();
                        report.rowsByPart.Add(part.Key, rows);
                    }
                    rows.Add(new AssemblyReportRow(product.Key, part.Value, product.Value.Count));
                }
            }

            return report;
        }

        private static void CountAssembly(AssemblyOccurrence node, Dictionary<string, Product> products, HashSet<string> branch,
            Dictionary<string, long> components)
        {
            if (!branch.Add(node.FilePath))
                throw new InvalidDataException($"Ciklikus ASM hivatkozás: {node.FilePath}");

            try
            {
                Increment(components, node.FilePath);
                var children = new Dictionary<string, long>(PathComparer);
                foreach (AssemblyOccurrence child in node.Children)
                {
                    if (child.IsPart || child.IsAssembly)
                        Increment(children, child.FilePath);
                }

                if (!products.TryGetValue(node.FilePath, out Product product))
                {
                    product = new Product(children);
                    products.Add(node.FilePath, product);
                }
                else if (children.Count != product.Children.Count ||
                    children.Any(child => !product.Children.TryGetValue(child.Key, out long count) || count != child.Value))
                {
                    throw new InvalidDataException($"Az ASM példányainak eltérő a közvetlen komponenslistája: {node.FilePath}");
                }
                product.Count = checked(product.Count + 1);

                foreach (AssemblyOccurrence child in node.Children)
                {
                    if (child.IsPart)
                        Increment(components, child.FilePath);
                    else if (child.IsAssembly)
                        CountAssembly(child, products, branch, components);
                }
            }
            finally
            {
                branch.Remove(node.FilePath);
            }
        }

        private static void Increment(Dictionary<string, long> counts, string path)
        {
            counts.TryGetValue(path, out long count);
            counts[path] = checked(count + 1);
        }

        internal IReadOnlyList<AssemblyReportRow> GetRows(string partPath)
        {
            if (rowsByPart.TryGetValue(AssemblyOccurrence.NormalizePath(partPath), out List<AssemblyReportRow> rows))
                return rows.AsReadOnly();
            return Array.Empty<AssemblyReportRow>();
        }

        internal IReadOnlyDictionary<string, long> UnassignedParts =>
            new System.Collections.ObjectModel.ReadOnlyDictionary<string, long>(unassignedParts);

        internal long GetTotal(string partPath) => GetRows(partPath).Sum(row => row.Total);

        internal IEnumerable<string> PartPaths => rowsByPart.Keys.OrderBy(path => path, PathComparer);

        internal IEnumerable<KeyValuePair<string, long>> Components =>
            componentCounts.OrderBy(item => Path.GetFileName(item.Key), PathComparer).ThenBy(item => item.Key, PathComparer);

        internal IEnumerable<string> GetDiagnosticLines()
        {
            yield return "Gyártmány | Gyártmány db.";
            foreach (var product in productCounts.OrderBy(p => Path.GetFileNameWithoutExtension(p.Key), PathComparer)
                .ThenBy(p => p.Key, PathComparer))
                yield return FormattableString.Invariant($"{Path.GetFileNameWithoutExtension(product.Key)} | {product.Value}");

            foreach (var part in rowsByPart.OrderBy(p => p.Key, PathComparer))
            {
                yield return part.Key;
                yield return "Gyártmány | Db./gyártmány | Gyártmány db. | Össz. db.";
                foreach (AssemblyReportRow row in part.Value)
                {
                    yield return FormattableString.Invariant(
                        $"{row.AssemblyId} | {row.PartsPerAssembly} | {row.AssemblyCount} | {row.Total}");
                }
                yield return "Összesen |  |  | " + GetTotal(part.Key).ToString(CultureInfo.InvariantCulture);
            }

            yield return "Gyártmányhoz nem rendelt elemek:";
            foreach (var part in unassignedParts.OrderBy(p => p.Key, PathComparer))
                yield return FormattableString.Invariant($"{part.Key} | {part.Value}");
        }
    }
}
