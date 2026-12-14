using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using System.Drawing;
using SolidEdgeDraft;
using SolidEdgeFrameworkSupport;

namespace SERajzGeneralo
{
    internal static class AssemblyReportTable
    {
        private const double Gap = 0.002;
        private const double LineTolerance = 0.0001;
        // A Table.Name csak olvasható, a táblához rendelt egyedi stílus a DFT-vel együtt tárolódik.
        private const string OwnedStyle = "SERajzGeneralo_Kimutatas_96BBA0F1";
        private static readonly string[] DetailHeaders = { "Gyártmány", "Db./gyártmány", "Gyártmány db.", "Össz. db." };

        internal static DrawingReportMode GetExistingMode(DraftDocument draft)
        {
            Table existing = draft.Tables.Cast<Table>().FirstOrDefault(table =>
                string.Equals(table.TableStyle, OwnedStyle, StringComparison.OrdinalIgnoreCase));
            return existing != null && existing.Columns.Count == 1
                ? DrawingReportMode.Simple : DrawingReportMode.Detailed;
        }

        internal static bool HasOwnedTable(DraftDocument draft) => draft.Tables.Cast<Table>().Any(table =>
            string.Equals(table.TableStyle, OwnedStyle, StringComparison.OrdinalIgnoreCase));

        internal static string Add(DraftDocument draft, Sheet sheet, string modelPath, AssemblyReport report,
            DrawingReportMode mode)
        {
            var settings = new AssemblyReportTableSettings { Mode = mode };
            return Write(draft, sheet, modelPath, report, null, settings);
        }

        internal static string Add(DraftDocument draft, Sheet sheet, string modelPath, AssemblyReport report,
            AssemblyReportTableSettings settings)
        {
            return Write(draft, sheet, modelPath, report, null, settings);
        }

        internal static string PlaceOrUpdate(DraftDocument draft, Sheet sheet, string modelPath, AssemblyReport report,
            Func<string, bool> confirmLegacy)
        {
            var settings = new AssemblyReportTableSettings();
            return PlaceOrUpdate(draft, sheet, modelPath, report, settings, confirmLegacy);
        }

        internal static string PlaceOrUpdate(DraftDocument draft, Sheet sheet, string modelPath, AssemblyReport report,
            AssemblyReportTableSettings settings, Func<string, bool> confirmLegacy)
        {
            Table owned = null;
            var unmarkedReports = new List<Table>();
            foreach (Table table in draft.Tables)
            {
                if (string.Equals(table.TableStyle, OwnedStyle, StringComparison.OrdinalIgnoreCase))
                {
                    if (owned != null)
                        throw new InvalidOperationException("A rajzon több programjelölésű kimutatás található.");
                    owned = table;
                }
                else
                {
                    foreach (TableTitle title in table.Titles)
                    {
                        string normalizedTitle = new string((title.value ?? string.Empty)
                            .Where(character => !char.IsWhiteSpace(character) && character != '-').ToArray());
                        if (!string.Equals(normalizedTitle, "GYÁRTMÁNYKIMUTATÁS", StringComparison.OrdinalIgnoreCase) &&
                            !string.Equals(normalizedTitle, "GYÁRTMÁNYLISTA", StringComparison.OrdinalIgnoreCase))
                            continue;
                        unmarkedReports.Add(table);
                        break;
                    }
                }
            }
            if (owned == null && unmarkedReports.Count != 0)
            {
                if (unmarkedReports.Count != 1 || !HasReportHeaders(unmarkedReports[0]))
                    throw new InvalidOperationException("A rajzon lévő, azonosító nélküli táblázatok közül nem azonosítható egyértelműen a korábbi kimutatás.");
                Table candidate = unmarkedReports[0];
                if (!confirmLegacy(candidate.Pages.Item(1).Sheet))
                    return null;
                owned = candidate;
            }

            AssemblyReportTableLayout requestedLayout = AssemblyReportTableLayout.Create(
                report.GetRows(modelPath), report.GetTotal(modelPath), settings);
            DrawingReportMode existingMode = owned != null && owned.Columns.Count == 1
                ? DrawingReportMode.Simple : DrawingReportMode.Detailed;
            if (owned != null && !requestedLayout.HasSameStructure(owned.Columns.Count, existingMode))
            {
                TablePage oldPage = owned.Pages.Item(1);
                oldPage.GetOrigin(out double oldRight, out double oldTop);
                int tableCount = draft.Tables.Count;
                string message = Write(draft, sheet, modelPath, report, null, settings);
                if (draft.Tables.Count <= tableCount)
                    return message;

                Table replacement = draft.Tables.Item(draft.Tables.Count);
                try
                {
                    replacement.Pages.Item(1).SetOrigin(oldRight, oldTop);
                    owned.Delete();
                    return message;
                }
                catch (Exception ex)
                {
                    try { replacement.Delete(); }
                    catch (Exception cleanupError)
                    {
                        throw new AggregateException("A táblázattípus-váltás nem sikerült, és az új táblázat eltávolítása sem sikerült.", ex, cleanupError);
                    }
                    throw new InvalidOperationException("Az új táblázat elkészült, de a korábbi táblázat nem távolítható el; a korábbi maradt érvényben.", ex);
                }
            }
            return Write(draft, sheet, modelPath, report, owned, settings);
        }

        internal static string FormatExisting(DraftDocument draft, AssemblyReportTableSettings settings)
        {
            settings.Validate();
            var ownedTables = draft.Tables.Cast<Table>()
                .Where(existingTable => string.Equals(existingTable.TableStyle, OwnedStyle, StringComparison.OrdinalIgnoreCase)).ToList();
            if (ownedTables.Count != 1)
                throw new InvalidOperationException(ownedTables.Count == 0
                    ? "Nem található a program saját gyártmánykimutatása a rajzon."
                    : "Több programjelölésű táblázat található; a formázás nem egyértelmű.");

            Table table = ownedTables[0];
            bool simple = table.Columns.Count == 1;
            if (!simple && table.Columns.Count % DetailHeaders.Length != 0)
                throw new InvalidOperationException("A program táblájának oszlopszáma nem érvényes.");
            DrawingReportMode actualMode = simple ? DrawingReportMode.Simple : DrawingReportMode.Detailed;
            var effective = settings.Copy();
            effective.Mode = actualMode;
            TablePage page = table.Pages.Item(1);
            Sheet sheet = draft.Sheets.Item(page.Sheet);
            page.GetOrigin(out double right, out double top);
            var originalHeaders = new string[table.Columns.Count];
            var originalWidths = new double[table.Columns.Count];
            for (int i = 0; i < table.Columns.Count; i++)
            {
                originalHeaders[i] = table.Columns.Item(i + 1).HeaderRowValue;
                originalWidths[i] = table.Columns.Item(i + 1).Width;
            }
            double oldHeaderHeight = table.HeaderFixedRowHeight;
            double oldDataHeight = table.DataFixedRowHeight;
            double oldTitleHeight = table.TitleFixedRowHeight;
            string oldTitle = table.Titles.Count > 0 ? table.Titles.Item(1).value : "";
            try
            {
                double[] measuredWidths = MeasureExistingColumnWidths(table, effective.FontHeight, actualMode);
                table.HeaderFixedRowHeight = effective.DataRowHeight *
                    (effective.WrapHeaders && actualMode == DrawingReportMode.Detailed ? 2 : 1);
                table.DataFixedRowHeight = effective.DataRowHeight;
                table.TitleFixedRowHeight = effective.DataRowHeight;
                table.WrapDataCellsToNewRow = false;
                if (table.Titles.Count > 0)
                {
                    table.Titles.Item(1).FontSize = effective.FontHeight;
                    table.Titles.Item(1).FitToWidth = false;
                }
                for (int i = 1; i <= table.Columns.Count; i++)
                {
                    TableColumn column = table.Columns.Item(i);
                    double configuredWidth = actualMode == DrawingReportMode.Simple ? effective.SimpleColumnWidth :
                        effective.DetailColumnWidths[(i - 1) % DetailHeaders.Length];
                    column.Width = Math.Max(configuredWidth, measuredWidths[i - 1]);
                    if (actualMode == DrawingReportMode.Detailed)
                        column.HeaderRowValue = effective.WrapHeaders && i % DetailHeaders.Length == 2
                            ? "Db./\ngyártmány"
                            : (effective.WrapHeaders && i % DetailHeaders.Length == 3 ? "Gyártmány\ndb." : DetailHeaders[(i - 1) % DetailHeaders.Length]);
                    column.HeaderRowFitToWidth = false;
                    column.DataFitToWidth = false;
                }
                if (table.Titles.Count > 0)
                    table.Titles.Item(1).value = actualMode == DrawingReportMode.Simple ? "GYÁRTMÁNY-\nLISTA" : "GYÁRTMÁNYKIMUTATÁS";
                var warnings = new List<string>();
                SetTableFont(draft, sheet, table, effective.FontHeight, warnings);
                table.Update();
                TablePage updated = table.Pages.Item(1);
                updated.SetOrigin(right, top);
                AddPlacementWarnings(table, updated, sheet, GetFrame(sheet, warnings), right, top, warnings);
                return string.Join(" ", warnings);
            }
            catch
            {
                table.HeaderFixedRowHeight = oldHeaderHeight;
                table.DataFixedRowHeight = oldDataHeight;
                table.TitleFixedRowHeight = oldTitleHeight;
                if (table.Titles.Count > 0) table.Titles.Item(1).value = oldTitle;
                for (int i = 0; i < originalHeaders.Length; i++)
                {
                    table.Columns.Item(i + 1).HeaderRowValue = originalHeaders[i];
                    table.Columns.Item(i + 1).Width = originalWidths[i];
                }
                table.Update();
                page.SetOrigin(right, top);
                throw;
            }
        }

        private static bool HasReportHeaders(Table table)
        {
            if (table.Columns.Count != 1 && table.Columns.Count % DetailHeaders.Length != 0)
                return false;
            if (table.Columns.Count == 1)
                return string.Equals(table.Columns.Item(1).HeaderRowValue, "Gyártmány", StringComparison.Ordinal);
            for (int i = 0; i < table.Columns.Count; i++)
            {
                if (!string.Equals(table.Columns.Item(i + 1).HeaderRowValue, DetailHeaders[i % DetailHeaders.Length], StringComparison.Ordinal) &&
                    !string.Equals(table.Columns.Item(i + 1).HeaderRowValue, DetailHeaders[i % DetailHeaders.Length].Replace("/", "/\n"), StringComparison.Ordinal))
                    return false;
            }
            return true;
        }

        private static string Write(DraftDocument draft, Sheet sheet, string modelPath, AssemblyReport report, Table existing,
            AssemblyReportTableSettings settings)
        {
            IReadOnlyList<AssemblyReportRow> rows = report.GetRows(modelPath);
            if (rows.Count == 0 && existing == null)
                return "Az elemhez nincs gyártmány a fő összeállításban.";

            AssemblyReportTableLayout layout;
            try
            {
                layout = AssemblyReportTableLayout.Create(rows, report.GetTotal(modelPath), settings);
            }
            catch (InvalidOperationException ex)
            {
                return "A kimutatás nem készült el: " + ex.Message;
            }

            if (existing != null)
                return Refresh(draft, existing, layout, settings);

            var warnings = new List<string>(layout.Warnings);
            Bounds frame = GetFrame(sheet, warnings);
            double right = frame.Right - Gap;
            double top = frame.Top - Gap;
            Table table = draft.Tables.Add();
            try
            {
                string fallbackStyle = TryApplyReportStyle(draft, sheet, table, warnings);
                SetTableFont(draft, sheet, table, settings.FontHeight, warnings);
                table.CreateNewSheetsForTable = false;
                table.MaintainSheetsWithTableSize = false;
                table.FillEndOfTableWithBlankRows = false;
                table.ReverseDisplayOrder = false;
                table.AnchorPoint = TableAnchorPoint.igUpperRight;
                table.ShowColumnHeader = true;
                table.NumberOfHeaderRows = 1;
                table.ColumnHeaderPosition = TitlePosition.igHeader;
                double rowHeight = settings.DataRowHeight;
                table.HeaderFixedRowHeight = rowHeight * (settings.WrapHeaders && settings.Mode == DrawingReportMode.Detailed ? 2 : 1);
                table.DataFixedRowHeight = rowHeight;
                table.TitleFixedRowHeight = rowHeight * Math.Max(1, layout.Title.Split(new[] { '\n' }, StringSplitOptions.None).Length);
                table.WrapDataCellsToNewRow = false;

                TableTitles titles = table.Titles;
                for (int i = titles.Count; i >= 1; i--)
                    titles.Item(i).Delete();
                TableTitle title = titles.Add();
                title.value = layout.Title;
                title.Position = TitlePosition.igHeader;
                title.Alignment = TextHorizontalAlignmentConstants.igTextHzAlignCenter;
                title.FitToWidth = false;
                title.FontSize = settings.FontHeight;

                TableColumns columns = table.Columns;
                int columnCount = layout.ColumnCount;
                double[] columnWidths = layout.CalculateColumnWidths(settings.FontHeight);
                for (int i = columns.Count; i > columnCount; i--)
                    columns.Item(i).Delete();
                for (int i = 1; i <= columnCount; i++)
                {
                    TableColumn column = i <= columns.Count ? columns.Item(i) : columns.Add(i - 1, true);
                    column.Show = true;
                    column.Width = columnWidths[i - 1];
                    column.CurrentHeaderRow = 1;
                    column.HeaderRowValue = layout.Headers[i - 1];
                    column.HeaderRowFitToWidth = false;
                    column.DataFitToWidth = false;
                }

                WriteRows(table, layout.Rows);
                table.SetOrigin(right, top);
                try
                {
                    table.Update();
                }
                catch (COMException ex) when (fallbackStyle != null)
                {
                    table.TableStyle = fallbackStyle;
                    table.Update();
                    AddStyleWarning(warnings, "Table.Update", ex);
                }
                TablePage page = table.Pages.Item(1);
                if (!string.Equals(page.Sheet, sheet.Name, StringComparison.Ordinal))
                    page.Sheet = sheet.Name;
                page.SetOrigin(right, top);
                AddPlacementWarnings(table, page, sheet, frame, right, top, warnings);
                return string.Join(" ", warnings);
            }
            catch (Exception ex)
            {
                try
                {
                    table.Delete();
                }
                catch (Exception cleanupError)
                {
                    throw new AggregateException("A félkész gyártmánykimutatás eltávolítása sikertelen.", ex, cleanupError);
                }
                throw;
            }
        }

        private static string Refresh(DraftDocument draft, Table table, AssemblyReportTableLayout layout,
            AssemblyReportTableSettings settings)
        {
            if (table.Columns.Count != layout.ColumnCount)
            {
                // A dinamikus oszlopszám változását külön, új táblán kell megépíteni, hogy hiba esetén
                // a már szerkesztett táblázat sértetlenül megmaradjon.
                throw new InvalidOperationException("A táblázat oszlopcsoportjainak száma megváltozott; biztonságos cseréhez új táblázat szükséges.");
            }
            TablePage originalPage = table.Pages.Item(1);
            Sheet sheet = draft.Sheets.Item(originalPage.Sheet);
            originalPage.GetOrigin(out double right, out double top);
            int columns = table.Columns.Count;

            var original = new string[table.Rows.Count][];
            for (int row = 0; row < original.Length; row++)
            {
                original[row] = new string[columns];
                for (int col = 0; col < columns; col++)
                    original[row][col] = table.get_Cell(row + 1, col + 1).value;
            }

            var warnings = new List<string>(layout.Warnings);
            Bounds frame = GetFrame(sheet, warnings);
            try
            {
                WriteRows(table, layout.Rows);
                PlaceUpdatedPage(table, sheet, right, top);
            }
            catch
            {
                WriteRows(table, original);
                PlaceUpdatedPage(table, sheet, right, top);
                throw;
            }

            AddPlacementWarnings(table, table.Pages.Item(1), sheet, frame, right, top, warnings);
            return string.Join(" ", warnings);
        }

        private static void PlaceUpdatedPage(Table table, Sheet sheet, double right, double top)
        {
            table.Update();
            TablePage page = table.Pages.Item(1);
            if (!string.Equals(page.Sheet, sheet.Name, StringComparison.Ordinal))
                page.Sheet = sheet.Name;
            page.SetOrigin(right, top);
        }

        private static void ConfigureTable(Table table, AssemblyReportTableLayout layout, AssemblyReportTableSettings settings)
        {
            double[] measuredWidths = layout.CalculateColumnWidths(settings.FontHeight);
            table.HeaderFixedRowHeight = settings.DataRowHeight *
                (settings.WrapHeaders && settings.Mode == DrawingReportMode.Detailed ? 2 : 1);
            table.DataFixedRowHeight = settings.DataRowHeight;
            table.TitleFixedRowHeight = settings.DataRowHeight;
            table.WrapDataCellsToNewRow = false;
            TableTitles titles = table.Titles;
            if (titles.Count == 0)
            {
                TableTitle title = titles.Add();
                title.Position = TitlePosition.igHeader;
                title.Alignment = TextHorizontalAlignmentConstants.igTextHzAlignCenter;
                title.FitToWidth = false;
            }
            for (int i = titles.Count; i > 1; i--)
                titles.Item(i).Delete();
            titles.Item(1).value = layout.Title;
            titles.Item(1).FontSize = settings.FontHeight;
            titles.Item(1).FitToWidth = false;

            TableColumns columns = table.Columns;
            ResizeColumns(columns, layout.ColumnCount);
            for (int i = 1; i <= layout.ColumnCount; i++)
            {
                TableColumn column = columns.Item(i);
                column.Show = true;
                double configuredWidth = settings.Mode == DrawingReportMode.Simple
                    ? settings.SimpleColumnWidth : settings.DetailColumnWidths[(i - 1) % DetailHeaders.Length];
                column.Width = Math.Max(configuredWidth, measuredWidths[i - 1]);
                column.CurrentHeaderRow = 1;
                column.HeaderRowValue = layout.Headers[i - 1];
                column.HeaderRowFitToWidth = false;
                column.DataFitToWidth = false;
            }
        }

        private static void ResizeColumns(TableColumns columns, int count)
        {
            for (int i = columns.Count; i > count; i--)
                columns.Item(i).Delete();
            for (int i = columns.Count; i < count; i++)
                columns.Add(i, true);
        }

        private static double[] MeasureExistingColumnWidths(Table table, double fontHeight, DrawingReportMode mode)
        {
            var widths = new double[table.Columns.Count];
            double margins = Math.Max(0.0005, fontHeight * 0.25) * 2.0;
            for (int columnIndex = 1; columnIndex <= table.Columns.Count; columnIndex++)
            {
                string header = table.Columns.Item(columnIndex).HeaderRowValue ?? string.Empty;
                int longest = header.Split(new[] { '\n' }, StringSplitOptions.None).Max(line => line.Length);
                for (int rowIndex = 1; rowIndex <= table.Rows.Count; rowIndex++)
                {
                    object value = table.get_Cell(rowIndex, columnIndex).value;
                    string text = value == null ? string.Empty : Convert.ToString(value, CultureInfo.CurrentCulture);
                    longest = Math.Max(longest, text.Split(new[] { '\n' }, StringSplitOptions.None).Max(line => line.Length));
                }
                if (mode == DrawingReportMode.Simple && columnIndex == 1)
                    longest = Math.Max(longest, "GYÁRTMÁNY-".Length);
                widths[columnIndex - 1] = Math.Max(fontHeight * 4.0, longest * fontHeight * 0.90 + margins);
            }
            return widths;
        }

        private static void SetTableFont(DraftDocument draft, Sheet sheet, Table table, double fontHeight,
            List<string> warnings)
        {
            try
            {
                TableStyles styles = draft.TableStyles;
                TableStyle style = FindStyle(styles.Count, i => styles.Item(i), item => item.Name, table.TableStyle);
                if (style == null)
                    throw new InvalidOperationException("A táblázat stílusa nem olvasható.");
                var textStyles = (SolidEdgeFramework.TextStyles)draft.TextStyles;
                var characterStyles = (SolidEdgeFramework.TextCharStyles)draft.TextCharStyles;
                foreach (string textName in new[] { style.TitleTextStyle, style.HeaderTextStyle, style.DataTextStyle })
                {
                    var text = FindStyle(textStyles.Count, i => textStyles.Item(i), item => item.Name, textName);
                    if (text == null) throw new InvalidOperationException($"A táblázat szövegstílusa nem található: {textName}");
                    var character = FindStyle(characterStyles.Count, i => characterStyles.Item(i), item => item.Name, text.CharStyleName);
                    if (character == null) throw new InvalidOperationException($"A táblázat karakterstílusa nem található: {text.CharStyleName}");
                    character.TextSize = fontHeight;
                    character.AspectRatio = 1.0;
                }
            }
            catch (Exception ex) when (ex is COMException || ex is InvalidCastException || ex is ArgumentException || ex is InvalidOperationException)
            {
                warnings.Add($"A betűmagasság nem állítható be, az alapstílus marad érvényben. HRESULT: 0x{ex.HResult:X8}{Environment.NewLine}{ex}");
            }
        }

        private static void WriteRows(Table table, string[][] values)
        {
            TableRows rows = table.Rows;
            for (int i = rows.Count; i > values.Length; i--)
                rows.Item(i).Delete();
            for (int i = 1; i <= values.Length; i++)
            {
                if (i > rows.Count)
                    rows.Add(i - 1, true);
                FillRow(table, i, values[i - 1]);
            }
        }

        private static string TryApplyReportStyle(DraftDocument draft, Sheet sheet, Table table, List<string> warnings)
        {
            string baseStyle = null;
            bool assigning = false;
            try
            {
                baseStyle = table.TableStyle;
                if (string.Equals(baseStyle, OwnedStyle, StringComparison.OrdinalIgnoreCase))
                    return null;

                string reportStyle = GetReportStyle(draft, sheet, ref baseStyle);
                assigning = true;
                table.TableStyle = reportStyle;
                return baseStyle;
            }
            catch (Exception ex) when (ex is COMException || ex is InvalidCastException ||
                ex is ArgumentException || ex is InvalidOperationException)
            {
                AddStyleWarning(warnings, nameof(TryApplyReportStyle), ex);
                if (assigning)
                {
                    try
                    {
                        if (!string.Equals(table.TableStyle, baseStyle, StringComparison.OrdinalIgnoreCase))
                            table.TableStyle = baseStyle;
                    }
                    catch (COMException restoreError)
                    {
                        warnings.Add($"Az eredeti stílus visszaállítása nem ellenőrizhető. HRESULT: 0x{restoreError.HResult:X8}" +
                            Environment.NewLine + restoreError);
                    }
                }
                return null;
            }
        }

        private static void AddStyleWarning(List<string> warnings, string operation, Exception ex)
        {
            warnings.Add($"Az egyedi formázás nem alkalmazható. A táblázat az eredeti stílussal készült. " +
                $"Metódus: {operation} | HRESULT: 0x{ex.HResult:X8}{Environment.NewLine}{ex}");
        }

        private static string GetReportStyle(DraftDocument draft, Sheet sheet, ref string baseStyle)
        {
            TableStyles styles = draft.TableStyles;
            TableStyle parent = string.IsNullOrWhiteSpace(baseStyle) && styles.Count > 0
                ? styles.Item(1)
                : FindStyle(styles.Count, i => styles.Item(i), style => style.Name, baseStyle);
            if (parent == null)
                throw new InvalidOperationException($"A táblázat alapstílusa nem található: „{baseStyle}”.");
            baseStyle = parent.Name;

            TableStyle owned = FindStyle(styles.Count, i => styles.Item(i), style => style.Name, OwnedStyle);

            var textStyles = (SolidEdgeFramework.TextStyles)draft.TextStyles;
            var characterStyles = (SolidEdgeFramework.TextCharStyles)draft.TextCharStyles;
            string title = CopyTextStyle(textStyles, characterStyles, parent.TitleTextStyle, "Cim", 0);
            string header = CopyTextStyle(textStyles, characterStyles, parent.HeaderTextStyle, "Fejlec", 0);
            string data = CopyTextStyle(textStyles, characterStyles, parent.DataTextStyle, "Adat", FindDataColor(sheet));
            if (owned == null)
                owned = styles.Add(OwnedStyle, baseStyle);
            owned.TitleTextStyle = title;
            owned.HeaderTextStyle = header;
            owned.DataTextStyle = data;
            return owned.Name;
        }

        private static string CopyTextStyle(SolidEdgeFramework.TextStyles textStyles,
            SolidEdgeFramework.TextCharStyles characterStyles, string parentName, string suffix, int color)
        {
            string name = OwnedStyle + "_" + suffix;
            var parent = FindStyle(textStyles.Count, i => textStyles.Item(i), style => style.Name, parentName);
            if (parent == null)
                throw new InvalidOperationException($"A táblázat szövegstílusa nem található: „{parentName}”.");

            var originalCharacter = FindStyle(characterStyles.Count, i => characterStyles.Item(i),
                style => style.Name, parent.CharStyleName);
            if (originalCharacter == null)
                throw new InvalidOperationException($"A táblázat karakterstílusa nem található: „{parent.CharStyleName}”.");
            var character = FindStyle(characterStyles.Count, i => characterStyles.Item(i), style => style.Name, name)
                ?? characterStyles.Add(name, originalCharacter.Name);
            character.Color = color;
            var text = FindStyle(textStyles.Count, i => textStyles.Item(i), style => style.Name, name)
                ?? textStyles.Add(name, parent.Name);
            text.CharStyleName = character.Name;
            return text.Name;
        }

        private static T FindStyle<T>(int count, Func<int, T> getItem, Func<T, string> getName, string wanted) where T : class
        {
            for (int i = 1; i <= count; i++)
            {
                T style = getItem(i);
                if (style != null && string.Equals(getName(style), wanted, StringComparison.OrdinalIgnoreCase))
                    return style;
            }
            return null;
        }

        private static int FindDataColor(Sheet sheet)
        {
            const int fallback = 0x8B8100; // Solid Edge RGB(0, 129, 139).
            try
            {
                Sheet background = sheet.Background;
                if (background == null)
                    return fallback;
                var candidates = new HashSet<int>();
                foreach (TextBox box in (TextBoxes)background.TextBoxes)
                {
                    if (box.Text?.Contains("%{") != true)
                        continue;
                    int color = box.Edit.Color;
                    Color rgb = ColorTranslator.FromOle(color);
                    if (rgb.G >= 45 && rgb.B >= 45 && Math.Abs(rgb.G - rgb.B) <= 70 &&
                        Math.Min(rgb.G, rgb.B) >= rgb.R + 25)
                        candidates.Add(color);
                }
                return candidates.Count == 1 ? candidates.Single() : fallback;
            }
            catch (Exception ex) when (ex is COMException || ex is InvalidCastException)
            {
                return fallback;
            }
        }

        private static Bounds GetFrame(Sheet sheet, List<string> warnings)
        {
            try
            {
                Bounds? frame = FindFrame(sheet);
                if (frame.HasValue)
                    return frame.Value;
            }
            catch (Exception ex) when (ex is COMException || ex is InvalidCastException)
            {
                warnings.Add($"A rajzkeret vizsgálata sikertelen: {ex.Message}");
            }
            warnings.Add("A rajzkeret nem azonosítható, ezért az elhelyezés a lapszélhez igazodik.");
            return new Bounds(0, 0, sheet.SheetSetup.SheetWidth, sheet.SheetSetup.SheetHeight);
        }

        private static void AddPlacementWarnings(Table table, TablePage page, Sheet sheet, Bounds frame,
            double right, double top, List<string> warnings)
        {
            if (table.Pages.Count != 1)
                warnings.Add("A gyártmánykimutatás több táblázatoldalra került.");
            try
            {
                if (!Fits(sheet, frame, right, top, page.Width, page.Height))
                    warnings.Add("A táblázat kilóghat a rajzkeretből vagy ütközhet egy nézettel vagy méretezéssel. Igazítsd kézzel.");
            }
            catch (Exception ex) when (ex is COMException || ex is InvalidCastException)
            {
                warnings.Add($"A táblázat helyigénye nem ellenőrizhető: {ex.Message}");
            }
        }

        private static void FillRow(Table table, int row, params string[] values)
        {
            for (int i = 0; i < values.Length; i++)
            {
                TableCell cell = table.get_Cell(row, i + 1);
                cell.value = values[i];
            }
        }

        private static string FormatCount(long count) => count.ToString(CultureInfo.InvariantCulture);

        private static bool Fits(Sheet sheet, Bounds frame, double right, double top, double width, double height)
        {
            if (!(width > 0) || !(height > 0))
                return false;
            var table = new Bounds(right - width, top - height, right, top);
            if (table.Left < frame.Left || table.Bottom < frame.Bottom || table.Right > frame.Right || table.Top > frame.Top)
                return false;

            foreach (DrawingView view in sheet.DrawingViews)
            {
                view.Range(out double x1, out double y1, out double x2, out double y2);
                if (table.Overlaps(new Bounds(x1, y1, x2, y2)))
                    return false;
            }

            foreach (Dimension dimension in (Dimensions)sheet.Dimensions)
            {
                dimension.Range(out double x1, out double y1, out double x2, out double y2);
                if (table.Overlaps(new Bounds(x1, y1, x2, y2)))
                    return false;
            }
            return true;
        }

        private static Bounds? FindFrame(Sheet sheet)
        {
            double width = sheet.SheetSetup.SheetWidth;
            double height = sheet.SheetSetup.SheetHeight;
            if (sheet.BackgroundVisible && sheet.Background != null)
            {
                Bounds? backgroundFrame = FindRectangle(sheet.Background.Lines2d, width, height);
                if (backgroundFrame.HasValue)
                    return backgroundFrame;
            }
            return FindRectangle(sheet.Lines2d, width, height);
        }

        private static Bounds? FindRectangle(Lines2d lines, double width, double height)
        {
            var horizontal = new List<Bounds>();
            var vertical = new List<Bounds>();
            foreach (Line2d line in lines)
            {
                line.Range(out double x1, out double y1, out double x2, out double y2);
                if (x1 < -LineTolerance || y1 < -LineTolerance ||
                    x2 > width + LineTolerance || y2 > height + LineTolerance)
                    continue;
                var span = new Bounds(x1, y1, x2, y2);
                if (Near(y1, y2) && x2 - x1 > width * 0.7)
                    horizontal.Add(span);
                if (Near(x1, x2) && y2 - y1 > height * 0.7)
                    vertical.Add(span);
            }

            // A teljes lapméretű külső vonal helyett a belső rajzkeret legyen a viszonyítási pont.
            Bounds? frame = null;
            foreach (Bounds top in horizontal)
            {
                foreach (Bounds right in vertical)
                {
                    if (!Near(top.Right, right.Right) || !Near(top.Top, right.Top) ||
                        !horizontal.Any(bottom => Near(bottom.Bottom, right.Bottom) &&
                            Near(bottom.Left, top.Left) && Near(bottom.Right, right.Right)) ||
                        !vertical.Any(left => Near(left.Left, top.Left) &&
                            Near(left.Bottom, right.Bottom) && Near(left.Top, top.Top)))
                        continue;
                    var candidate = new Bounds(top.Left, right.Bottom, right.Right, top.Top);
                    if (!frame.HasValue || candidate.Area < frame.Value.Area)
                        frame = candidate;
                }
            }
            return frame;
        }

        private static bool Near(double a, double b) => Math.Abs(a - b) <= LineTolerance;

        private struct Bounds
        {
            internal Bounds(double left, double bottom, double right, double top)
            {
                Left = left;
                Bottom = bottom;
                Right = right;
                Top = top;
            }

            internal double Left { get; }
            internal double Bottom { get; }
            internal double Right { get; }
            internal double Top { get; }
            internal double Area => (Right - Left) * (Top - Bottom);

            internal bool Overlaps(Bounds other) =>
                Left <= other.Right && Right >= other.Left && Bottom <= other.Top && Top >= other.Bottom;
        }
    }
}
