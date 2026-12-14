using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Xml.Linq;

namespace SERajzGeneralo
{
    internal static class AssemblyReportExcel
    {
        private static readonly XNamespace X = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
        private static readonly XNamespace R = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
        private static readonly XNamespace PackageR = "http://schemas.openxmlformats.org/package/2006/relationships";
        private static readonly XNamespace Types = "http://schemas.openxmlformats.org/package/2006/content-types";
        private const string ExcelType = "application/vnd.openxmlformats-officedocument.spreadsheetml.";

        private sealed class SheetData
        {
            internal SheetData(string name, string[] headers, IEnumerable<object[]> rows)
            {
                Name = name;
                Headers = headers;
                Rows = rows.ToList();
                if (Rows.Count >= 1048576)
                    throw new InvalidDataException($"A(z) {name} munkalap meghaladja az Excel sorhatárát.");
            }

            internal string Name { get; }
            internal string[] Headers { get; }
            internal List<object[]> Rows { get; }
            internal string Range => $"A1:{(char)('A' + Headers.Length - 1)}{Math.Max(2, Rows.Count + 1)}";
        }

        internal static void Save(string fileName, AssemblyReport report)
        {
            if (report == null) throw new ArgumentNullException(nameof(report));
            SheetData[] sheets = GetSheets(report).ToArray();
            string path = Path.GetFullPath(fileName);
            string temporary = Path.Combine(Path.GetDirectoryName(path), $".{Guid.NewGuid():N}.xlsx.tmp");
            try
            {
                using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                using (var zip = new ZipArchive(stream, ZipArchiveMode.Create))
                    WriteWorkbook(zip, sheets);
                if (File.Exists(path))
                    File.Replace(temporary, path, null);
                else
                    File.Move(temporary, path);
            }
            finally
            {
                if (File.Exists(temporary))
                    File.Delete(temporary);
            }
        }

        private static IEnumerable<SheetData> GetSheets(AssemblyReport report)
        {
            var components = report.Components.ToList();
            var duplicateNames = new HashSet<string>(components.GroupBy(item => Path.GetFileName(item.Key),
                StringComparer.OrdinalIgnoreCase).Where(group => group.Count() > 1).Select(group => group.Key),
                StringComparer.OrdinalIgnoreCase);
            var duplicateProductIds = new HashSet<string>(report.PartPaths.SelectMany(report.GetRows)
                .GroupBy(row => row.AssemblyId, StringComparer.OrdinalIgnoreCase)
                .Where(group => group.Select(row => row.AssemblyPath).Distinct(StringComparer.OrdinalIgnoreCase).Skip(1).Any())
                .Select(group => group.Key), StringComparer.OrdinalIgnoreCase);
            string PartName(string path) => duplicateNames.Contains(Path.GetFileName(path)) ? path : Path.GetFileName(path);

            yield return new SheetData("Gyártmánykimutatás",
                new[] { "Elem", "Gyártmány", "Db./gyártmány", "Gyártmány db.", "Össz. db." },
                from path in report.PartPaths
                from row in report.GetRows(path)
                select new object[] { PartName(path), duplicateProductIds.Contains(row.AssemblyId) ? row.AssemblyPath : row.AssemblyId,
                    row.PartsPerAssembly, row.AssemblyCount, row.Total });

            yield return new SheetData("Elemösszesítő", new[] { "Elem", "Összes darabszám" },
                components.Where(item => !AssemblyOccurrence.HasExtension(item.Key, ".asm"))
                    .Select(item => new object[] { PartName(item.Key), item.Value }));

            bool showPath = duplicateNames.Count != 0;
            yield return new SheetData("Teljes darabjegyzék", showPath
                ? new[] { "Megnevezés", "Fájltípus", "Összes darabszám", "Teljes fájlútvonal" }
                : new[] { "Megnevezés", "Fájltípus", "Összes darabszám" },
                components.Select(item =>
                {
                    string type = Path.GetExtension(item.Key).TrimStart('.').ToUpperInvariant();
                    return showPath
                        ? new object[] { Path.GetFileName(item.Key), type, item.Value, item.Key }
                        : new object[] { Path.GetFileName(item.Key), type, item.Value };
                }));

            if (report.UnassignedParts.Count > 0 || report.DiagnosticWarnings.Count > 0)
                yield return new SheetData("Diagnosztika", new[] { "Típus", "Részletek", "Darabszám" },
                    report.UnassignedParts.OrderBy(item => item.Key, StringComparer.OrdinalIgnoreCase)
                        .Select(item => new object[] { "Gyártmányhoz nem rendelt elem", item.Key, item.Value })
                        .Concat(report.DiagnosticWarnings.Select(warning => new object[] { "Figyelmeztetés", warning, null })));
        }

        private static void WriteWorkbook(ZipArchive zip, SheetData[] sheets)
        {
            var content = new XElement(Types + "Types",
                new XElement(Types + "Default", new XAttribute("Extension", "rels"),
                    new XAttribute("ContentType", "application/vnd.openxmlformats-package.relationships+xml")),
                new XElement(Types + "Default", new XAttribute("Extension", "xml"), new XAttribute("ContentType", "application/xml")),
                ContentOverride("xl/workbook.xml", "sheet.main"),
                ContentOverride("xl/styles.xml", "styles"));
            var workbookSheets = new XElement(X + "sheets");
            var workbookRelationships = new XElement(PackageR + "Relationships");
            for (int i = 0; i < sheets.Length; i++)
            {
                int id = i + 1;
                SheetData sheet = sheets[i];
                string sheetPath = $"worksheets/sheet{id}.xml";
                string tablePath = $"tables/table{id}.xml";
                content.Add(ContentOverride("xl/" + sheetPath, "worksheet"), ContentOverride("xl/" + tablePath, "table"));
                workbookSheets.Add(new XElement(X + "sheet", new XAttribute("name", sheet.Name),
                    new XAttribute("sheetId", id), new XAttribute(R + "id", $"rId{id}")));
                workbookRelationships.Add(Relationship($"rId{id}", "worksheet", sheetPath));
                Write(zip, "xl/" + sheetPath, Worksheet(sheet));
                Write(zip, $"xl/worksheets/_rels/sheet{id}.xml.rels",
                    new XElement(PackageR + "Relationships", Relationship("rId1", "table", "../" + tablePath)));
                Write(zip, "xl/" + tablePath, Table(sheet, id));
            }
            workbookRelationships.Add(Relationship($"rId{sheets.Length + 1}", "styles", "styles.xml"));
            Write(zip, "[Content_Types].xml", content);
            Write(zip, "_rels/.rels",
                new XElement(PackageR + "Relationships", Relationship("rId1", "officeDocument", "xl/workbook.xml")));
            Write(zip, "xl/workbook.xml", new XElement(X + "workbook", new XAttribute(XNamespace.Xmlns + "r", R),
                new XElement(X + "bookViews", new XElement(X + "workbookView")), workbookSheets));
            Write(zip, "xl/_rels/workbook.xml.rels", workbookRelationships);
            Write(zip, "xl/styles.xml", Styles());
        }

        private static XElement Worksheet(SheetData sheet)
        {
            var columns = new XElement(X + "cols");
            for (int i = 0; i < sheet.Headers.Length; i++)
            {
                int column = i;
                int width = sheet.Rows.Aggregate(sheet.Headers[i].Length,
                    (length, row) => Math.Max(length, Convert.ToString(row[column], CultureInfo.InvariantCulture).Length));
                columns.Add(new XElement(X + "col", new XAttribute("min", i + 1), new XAttribute("max", i + 1),
                    new XAttribute("width", Math.Min(120, Math.Max(12, width + 5))), new XAttribute("customWidth", 1)));
            }

            var data = new XElement(X + "sheetData", Row(1, sheet.Headers));
            for (int i = 0; i < sheet.Rows.Count; i++)
                data.Add(Row(i + 2, sheet.Rows[i]));
            if (sheet.Rows.Count == 0)
                data.Add(new XElement(X + "row", new XAttribute("r", 2)));

            return new XElement(X + "worksheet", new XAttribute(XNamespace.Xmlns + "r", R),
                new XElement(X + "sheetViews", new XElement(X + "sheetView", new XAttribute("workbookViewId", 0),
                    new XElement(X + "pane", new XAttribute("ySplit", 1), new XAttribute("topLeftCell", "A2"),
                        new XAttribute("activePane", "bottomLeft"), new XAttribute("state", "frozen")),
                    new XElement(X + "selection", new XAttribute("pane", "bottomLeft"),
                        new XAttribute("activeCell", "A2"), new XAttribute("sqref", "A2")))),
                columns, data, new XElement(X + "tableParts", new XAttribute("count", 1),
                    new XElement(X + "tablePart", new XAttribute(R + "id", "rId1"))));
        }

        private static XElement Row(int number, object[] values)
        {
            var row = new XElement(X + "row", new XAttribute("r", number));
            for (int i = 0; i < values.Length; i++)
            {
                if (values[i] == null) continue;
                var cell = new XElement(X + "c", new XAttribute("r", $"{(char)('A' + i)}{number}"));
                if (number == 1) cell.Add(new XAttribute("s", 1));
                if (values[i] is long count)
                    cell.Add(new XAttribute("t", "n"), new XElement(X + "v", count));
                else
                    cell.Add(new XAttribute("t", "inlineStr"),
                        new XElement(X + "is", new XElement(X + "t", new XAttribute(XNamespace.Xml + "space", "preserve"), values[i])));
                row.Add(cell);
            }
            return row;
        }

        private static XElement Table(SheetData sheet, int id)
        {
            string name = $"SERajzGeneralo{id}";
            return new XElement(X + "table", new XAttribute("id", id), new XAttribute("name", name),
                new XAttribute("displayName", name), new XAttribute("ref", sheet.Range), new XAttribute("totalsRowShown", 0),
                new XElement(X + "autoFilter", new XAttribute("ref", sheet.Range)),
                new XElement(X + "tableColumns", new XAttribute("count", sheet.Headers.Length),
                    sheet.Headers.Select((header, i) => new XElement(X + "tableColumn",
                        new XAttribute("id", i + 1), new XAttribute("name", header)))),
                new XElement(X + "tableStyleInfo", new XAttribute("name", "TableStyleMedium2"), new XAttribute("showRowStripes", 1)));
        }

        private static XElement Styles() => XElement.Parse($@"<styleSheet xmlns=""{X}"">
  <fonts count=""2""><font><sz val=""11""/><name val=""Calibri""/></font><font><b/><sz val=""11""/><name val=""Calibri""/></font></fonts>
  <fills count=""2""><fill><patternFill patternType=""none""/></fill><fill><patternFill patternType=""gray125""/></fill></fills>
  <borders count=""1""><border><left/><right/><top/><bottom/><diagonal/></border></borders>
  <cellStyleXfs count=""1""><xf numFmtId=""0"" fontId=""0"" fillId=""0"" borderId=""0""/></cellStyleXfs>
  <cellXfs count=""2""><xf numFmtId=""0"" fontId=""0"" fillId=""0"" borderId=""0"" xfId=""0""/><xf numFmtId=""0"" fontId=""1"" fillId=""0"" borderId=""0"" xfId=""0"" applyFont=""1""/></cellXfs>
  <cellStyles count=""1""><cellStyle name=""Normal"" xfId=""0"" builtinId=""0""/></cellStyles>
</styleSheet>");

        private static XElement Relationship(string id, string type, string target) =>
            new XElement(PackageR + "Relationship", new XAttribute("Id", id),
                new XAttribute("Type", $"{R}/{type}"), new XAttribute("Target", target));

        private static XElement ContentOverride(string path, string type) =>
            new XElement(Types + "Override", new XAttribute("PartName", "/" + path),
                new XAttribute("ContentType", ExcelType + type + "+xml"));

        private static void Write(ZipArchive zip, string path, XElement document)
        {
            using (Stream stream = zip.CreateEntry(path).Open())
                document.Save(stream);
        }
    }
}
