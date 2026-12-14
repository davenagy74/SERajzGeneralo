using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace SERajzGeneralo
{
    internal enum DrawingReportMode
    {
        None,
        Detailed,
        Simple
    }

    internal enum AssemblyReportManagementAction
    {
        PlaceOrRefresh,
        ChangeType
    }

    internal sealed class AssemblyReportTableSettings
    {
        internal DrawingReportMode Mode { get; set; } = DrawingReportMode.Detailed;
        internal int ColumnGroups { get; set; } = 1;
        internal int MaxDataRows { get; set; } = 30;
        internal double FontHeight { get; set; } = 0.0025;
        internal double DataRowHeight { get; set; } = 0.005;
        internal double[] DetailColumnWidths { get; set; } = new[] { 0.029, 0.027, 0.029, 0.020 };
        internal double SimpleColumnWidth { get; set; } = 0.023;
        internal bool WrapHeaders { get; set; } = false;

        internal void Validate()
        {
            if (Mode == DrawingReportMode.None)
                throw new ArgumentException("A táblázatkezeléshez válassz táblázattípust.");
            if (ColumnGroups < 1 || ColumnGroups > 4)
                throw new ArgumentOutOfRangeException(nameof(ColumnGroups), "Az oszlopcsoportok száma 1 és 4 között lehet.");
            if (MaxDataRows < 1 || MaxDataRows > 500)
                throw new ArgumentOutOfRangeException(nameof(MaxDataRows), "A maximális adatsorszám 1 és 500 között lehet.");
            if (FontHeight < 0.001 || FontHeight > 0.01 || DataRowHeight < FontHeight * 1.4 || DataRowHeight > 0.02)
                throw new ArgumentOutOfRangeException(nameof(FontHeight), "A betű- vagy sormagasság kívül esik az engedélyezett tartományon.");
            double[] minimumWidths = { 0.023, 0.020, 0.020, 0.020 };
            if (DetailColumnWidths == null || DetailColumnWidths.Length != 4 ||
                DetailColumnWidths.Where((width, index) => width < minimumWidths[index] || width > 0.100).Any() ||
                SimpleColumnWidth < 0.023 || SimpleColumnWidth > 0.100)
                throw new ArgumentOutOfRangeException(nameof(DetailColumnWidths), "Az oszlopszélesség a fejléc olvashatóságához előírt minimum alá csökkent.");
        }

        internal AssemblyReportTableSettings Copy() => new AssemblyReportTableSettings
        {
            Mode = Mode,
            ColumnGroups = ColumnGroups,
            MaxDataRows = MaxDataRows,
            FontHeight = FontHeight,
            DataRowHeight = DataRowHeight,
            DetailColumnWidths = (double[])DetailColumnWidths.Clone(),
            SimpleColumnWidth = SimpleColumnWidth,
            WrapHeaders = WrapHeaders
        };
    }

    internal sealed class AssemblyReportTableLayout
    {
        private AssemblyReportTableLayout(string title, string[] headers, string[][] rows, int columnCount,
            IReadOnlyList<string> warnings, DrawingReportMode mode)
        {
            Title = title;
            Headers = headers;
            Rows = rows;
            ColumnCount = columnCount;
            Warnings = warnings;
            Mode = mode;
        }

        internal string Title { get; }
        internal string[] Headers { get; }
        internal string[][] Rows { get; }
        internal int ColumnCount { get; }
        internal IReadOnlyList<string> Warnings { get; }
        internal DrawingReportMode Mode { get; }
        internal bool HasSameStructure(int existingColumnCount, DrawingReportMode existingMode) =>
            ColumnCount == existingColumnCount && Mode == existingMode;

        internal double[] CalculateColumnWidths(double fontHeight)
        {
            if (fontHeight <= 0)
                throw new ArgumentOutOfRangeException(nameof(fontHeight));
            var widths = new double[ColumnCount];
            double cellMargins = Math.Max(0.0005, fontHeight * 0.25) * 2.0;
            for (int column = 0; column < ColumnCount; column++)
            {
                int longest = LongestLineLength(Headers[column]);
                foreach (string[] row in Rows)
                    longest = Math.Max(longest, LongestLineLength(row[column]));
                if (Mode == DrawingReportMode.Simple && column == 0)
                    longest = Math.Max(longest, LongestLineLength(Title.Split(new[] { '\n' }, StringSplitOptions.None)[0]));
                widths[column] = Math.Max(fontHeight * 4.0, longest * fontHeight * 0.90 + cellMargins);
            }
            return widths;
        }

        private static int LongestLineLength(string value) => (value ?? string.Empty)
            .Split(new[] { '\n' }, StringSplitOptions.None).Max(line => line.Length);

        internal static AssemblyReportTableLayout Create(IReadOnlyList<AssemblyReportRow> productRows,
            long total, AssemblyReportTableSettings settings)
        {
            if (productRows == null) throw new ArgumentNullException(nameof(productRows));
            if (settings == null) throw new ArgumentNullException(nameof(settings));
            settings.Validate();

            bool simple = settings.Mode == DrawingReportMode.Simple;
            int columnsPerGroup = simple ? 1 : 4;
            var warnings = new List<string>();
            if (simple)
            {
                string[] names = productRows.Select(row => row.AssemblyId)
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .OrderBy(name => name, StringComparer.CurrentCultureIgnoreCase).ToArray();
                GetDimensions(names.Length, settings, warnings, out int groups, out int dataRows);
                int columnCount = checked(groups * columnsPerGroup);
                var headers = CreateHeaders(simple, settings, groups);
                var rows = CreateBlankRows(dataRows, columnCount);
                for (int i = 0; i < names.Length; i++)
                    rows[i % dataRows][i / dataRows] = names[i];
                return new AssemblyReportTableLayout("GYÁRTMÁNY-\nLISTA", headers, rows, columnCount,
                    warnings.AsReadOnly(), DrawingReportMode.Simple);
            }

            AssemblyReportRow[] ordered = productRows.OrderBy(row => row.AssemblyId, StringComparer.CurrentCultureIgnoreCase)
                .ThenBy(row => row.AssemblyPath, StringComparer.OrdinalIgnoreCase).ToArray();
            GetDimensions(ordered.Length, settings, warnings, out int actualGroups, out int actualDataRows);
            int detailedColumnCount = checked(actualGroups * columnsPerGroup);
            var detailedHeaders = CreateHeaders(simple, settings, actualGroups);
            var detailedRows = CreateBlankRows(actualDataRows + 1, detailedColumnCount);
            for (int i = 0; i < ordered.Length; i++)
            {
                int group = i / actualDataRows;
                int row = i % actualDataRows;
                int col = group * 4;
                AssemblyReportRow item = ordered[i];
                detailedRows[row][col] = item.AssemblyId;
                detailedRows[row][col + 1] = item.PartsPerAssembly.ToString(CultureInfo.InvariantCulture);
                detailedRows[row][col + 2] = item.AssemblyCount.ToString(CultureInfo.InvariantCulture);
                detailedRows[row][col + 3] = item.Total.ToString(CultureInfo.InvariantCulture);
            }
            detailedRows[actualDataRows][0] = "Összesen";
            detailedRows[actualDataRows][detailedColumnCount - 1] = total.ToString(CultureInfo.InvariantCulture);
            return new AssemblyReportTableLayout("GYÁRTMÁNYKIMUTATÁS", detailedHeaders, detailedRows,
                detailedColumnCount, warnings.AsReadOnly(), DrawingReportMode.Detailed);
        }

        private static string[] CreateHeaders(bool simple, AssemblyReportTableSettings settings, int groups)
        {
            int columnsPerGroup = simple ? 1 : 4;
            var headers = new string[checked(groups * columnsPerGroup)];
            string[] groupHeaders = simple
                ? new[] { "Gyártmány" }
                : new[] { "Gyártmány", settings.WrapHeaders ? "Db./\ngyártmány" : "Db./gyártmány",
                    settings.WrapHeaders ? "Gyártmány\ndb." : "Gyártmány db.", "Össz. db." };
            for (int group = 0; group < groups; group++)
                Array.Copy(groupHeaders, 0, headers, group * columnsPerGroup, columnsPerGroup);
            return headers;
        }

        private static void GetDimensions(int itemCount, AssemblyReportTableSettings settings,
            List<string> warnings, out int groups, out int rows)
        {
            if (itemCount == 0)
            {
                groups = 1;
                rows = 0;
                return;
            }
            int requiredGroups = (int)Math.Ceiling(itemCount / (double)settings.MaxDataRows);
            if (requiredGroups <= settings.ColumnGroups)
            {
                groups = Math.Max(1, requiredGroups);
                rows = Math.Min(itemCount, settings.MaxDataRows);
                return;
            }
            groups = settings.ColumnGroups;
            rows = (int)Math.Ceiling(itemCount / (double)groups);
            warnings.Add($"A gyártmányok száma meghaladta a csoportonkénti {settings.MaxDataRows} adatsort; a táblázat {rows} sorra bővült, minden gyártmányt megtartva.");
        }

        private static string[][] CreateBlankRows(int rowCount, int columnCount)
        {
            var rows = new string[rowCount][];
            for (int row = 0; row < rowCount; row++)
            {
                rows[row] = new string[columnCount];
                for (int column = 0; column < columnCount; column++)
                    rows[row][column] = string.Empty;
            }
            return rows;
        }
    }
}
