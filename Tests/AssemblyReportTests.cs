using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Xml.Linq;

namespace SERajzGeneralo
{
    internal static class AssemblyReportTests
    {
        private static AssemblyOccurrence Node(string name, params AssemblyOccurrence[] children)
        {
            return new AssemblyOccurrence(Path.Combine(Path.GetTempPath(), "SyntheticAssemblyReport", name), children);
        }

        private static void Equal<T>(T expected, T actual, string label)
        {
            if (!Equals(expected, actual))
                throw new Exception($"{label}: várt {expected}, kapott {actual}.");
        }

        private static void ExpectInvalid(Action action, string label)
        {
            try { action(); }
            catch (InvalidDataException) { return; }
            throw new Exception("Hiányzó hiba: " + label);
        }

        private static void Main()
        {
            var part = Node("talp.par");
            var plate = Node("Fedel.PSM");
            var otherPath = Node(@"masik\talp.par");
            var nested = Node("al.asm", part, plate);
            var product = Node("MG001.asm", nested, nested, Node(@"mappa\..\TALP.PAR"), otherPath);
            var report = AssemblyReport.Create(Node("ÖSSZEÁLLÍTÁS.asm",
                Node("K001.asm", part, part, Node("rajz.dft")), product, product, plate, Node("adat.cfg")));

            var rows = report.GetRows(part.FilePath);
            Equal(3, rows.Count, "Közvetlen szülők");
            var nestedRow = rows.Single(row => row.AssemblyPath == nested.FilePath);
            Equal(1L, nestedRow.PartsPerAssembly, "Közvetlen alkatrész a beágyazott ASM-ben");
            Equal(4L, nestedRow.AssemblyCount, "Beágyazott ASM ismétlődése");
            Equal(2L, rows.Single(row => row.AssemblyId == "MG001").Total, "Csak a közvetlen PAR számít az MG001-hez");
            Equal(2L, rows.Single(row => row.AssemblyId == "K001").Total, "K001 összes");
            Equal(8L, report.GetTotal(part.FilePath), "Teljes gyártandó darabszám");
            Equal(2L, report.GetTotal(otherPath.FilePath), "Azonos fájlnév más útvonalon");
            Equal(4L, report.GetTotal(plate.FilePath), "PSM gyártmányokban");
            Equal(1L, report.UnassignedParts[plate.FilePath], "Közvetlenül a fő ASM-be helyezett PSM");
            Equal(1, report.UnassignedParts.Count, "Egyéb kiterjesztések kihagyása");
            Equal(0, report.GetRows(Node("üres.par").FilePath).Count, "Ismeretlen elem");
            Equal(true, report.GetDiagnosticLines().Contains("Összesen |  |  | 8"), "Összesen diagnosztikai sor");

            ExpectInvalid(() => AssemblyReport.Create(Node("main.asm", Node("P001.asm", part), Node("P001.asm"))),
                "Azonos gyártmány eltérő tartalommal");
            ExpectInvalid(() => AssemblyReport.Create(Node("main.asm", Node("G101.asm", Node("MAIN.ASM")))),
                "Ciklikus ASM hivatkozás");
            ExpectInvalid(() => AssemblyReport.Create(Node("main.asm",
                Node("A.asm", Node("sub.asm", part)), Node("B.asm", Node("SUB.ASM", plate)))),
                "Eltérő közvetlen tartalom különböző szülők alatt");
            VerifyImmediateParents();
            VerifyFullBillOfMaterials();
            VerifyExcel(report);
            Console.WriteLine("AssemblyReportTests: OK");
        }

        private static void VerifyImmediateParents()
        {
            var part = Node("talp.par");
            var leaf = Node("rész.asm", part, part);
            var alternatePath = Node(@"másik\rész.asm", part);
            var middle = Node("FÖDÉM.asm", Node("keret.asm", leaf, leaf), alternatePath);
            var report = AssemblyReport.Create(Node("main.asm", middle, middle, leaf, part, Node("külön.asm", part)));
            var rows = report.GetRows(part.FilePath);
            Equal(3, rows.Count, "Csak a közvetlen szülők szerepelnek");
            Equal(5L, rows.Single(row => row.AssemblyPath == leaf.FilePath).AssemblyCount, "Különböző mélységeken ismétlődő ASM");
            Equal(2L, rows.Single(row => row.AssemblyPath == alternatePath.FilePath).AssemblyCount, "Azonos ASM név, eltérő útvonal");
            Equal(14L, report.Components.Single(item => item.Key == part.FilePath).Value, "A teljes alkatrészdarabszám megmarad");
            Equal(14L, rows.Sum(row => row.Total) + report.UnassignedParts[part.FilePath], "A besorolt és közvetlen darabok összege");
        }

        private static void VerifyFullBillOfMaterials()
        {
            var loosePart = Node("alátét.par");
            var plate = Node("lemez.psm");
            var nested = Node("rész.asm", plate, plate);
            var product = Node("gyártmány.asm", nested, nested);
            var sameName = Node(@"másik\gyártmány.asm", loosePart);
            var root = Node("main.asm", product, product, sameName, loosePart, plate, Node("rajz.dft"));
            var report = AssemblyReport.Create(root);
            var bom = report.Components.ToDictionary(item => item.Key, item => item.Value, StringComparer.OrdinalIgnoreCase);
            Equal(2L, bom[product.FilePath], "Ismétlődő közvetlen ASM");
            Equal(1L, bom[sameName.FilePath], "Azonos nevű, eltérő útvonalú közvetlen ASM");
            Equal(4L, bom[nested.FilePath], "Beágyazott ASM ismétlődése");
            Equal(9L, bom[plate.FilePath], "Beágyazott és közvetlen PSM összesen");
            Equal(8L, report.GetTotal(plate.FilePath), "A DFT-kimutatás gyártmányhoz kötött része");
            Equal(2L, bom[loosePart.FilePath], "Gyártmányban és közvetlenül szereplő PAR");
            Equal(false, bom.ContainsKey(root.FilePath), "A fő ASM nem komponens");
            Equal(false, bom.ContainsKey(Node("rajz.dft").FilePath), "A DFT kimarad a darabjegyzékből");
            Equal(false, bom.ContainsKey(Node("be_nem_epitett.par").FilePath), "A be nem épített PAR kimarad");
        }

        private static void VerifyExcel(AssemblyReport report)
        {
            string path = Path.Combine(Path.GetTempPath(), $"AssemblyReport-{Guid.NewGuid():N}.xlsx");
            try
            {
                AssemblyReportExcel.Save(path, report);
                using (var stream = File.OpenRead(path))
                using (var zip = new ZipArchive(stream, ZipArchiveMode.Read))
                {
                    XNamespace x = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
                    var names = ReadXml(zip, "xl/workbook.xml").Descendants(x + "sheet").Select(el => (string)el.Attribute("name"));
                    Equal("Gyártmánykimutatás|Elemösszesítő|Teljes darabjegyzék|Diagnosztika",
                        string.Join("|", names), "A munkalapok neve és sorrendje");
                    for (int i = 1; i <= 3; i++)
                    {
                        var table = ReadXml(zip, $"xl/tables/table{i}.xml").Root;
                        var sheet = ReadXml(zip, $"xl/worksheets/sheet{i}.xml");
                        Equal((string)table.Attribute("ref"), (string)table.Element(x + "autoFilter").Attribute("ref"),
                            "Natív táblázat AutoFilter tartománya");
                        Equal("frozen", (string)sheet.Descendants(x + "pane").Single().Attribute("state"), "Rögzített fejléc");
                        Equal(true, sheet.Descendants(x + "c").Any(cell => (string)cell.Attribute("t") == "n"),
                            "A darabszám numerikus cella");
                    }
                    var summary = ReadXml(zip, "xl/worksheets/sheet2.xml");
                    var plateCells = summary.Descendants(x + "row").Single(row => row.Descendants(x + "t")
                        .Any(t => string.Equals(t.Value, "Fedel.PSM", StringComparison.OrdinalIgnoreCase)));
                    Equal("5", plateCells.Descendants(x + "v").Single().Value, "Közvetlenül beépített PSM az Excel-összesítésben");
                }
            }
            finally
            {
                if (File.Exists(path)) File.Delete(path);
            }
        }

        private static XDocument ReadXml(ZipArchive zip, string name)
        {
            using (Stream stream = zip.GetEntry(name).Open())
                return XDocument.Load(stream);
        }
    }
}
