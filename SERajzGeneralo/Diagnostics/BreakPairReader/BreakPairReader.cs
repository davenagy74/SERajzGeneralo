using System;
using System.Globalization;
using System.Runtime.InteropServices;

namespace SERajzGeneralo.Diagnostics
{
    internal static class BreakPairReader
    {
        [STAThread]
        private static int Main()
        {
            OleMessageFilter.Register();
            try
            {
                dynamic application = Marshal.GetActiveObject("SolidEdge.Application");
                dynamic document = application.ActiveDocument;
                if (document == null)
                {
                    Console.Error.WriteLine("Nincs aktív Solid Edge dokumentum.");
                    return 2;
                }

                Console.WriteLine("Aktív dokumentum: " + ReadValue(() => (string)document.FullName));
                Console.WriteLine("Dokumentumtípus: " + document.GetType().FullName);
                dynamic sheets = document.Sheets;
                int sheetCount = Convert.ToInt32(sheets.Count, CultureInfo.InvariantCulture);
                for (int sheetIndex = 1; sheetIndex <= sheetCount; sheetIndex++)
                {
                    dynamic sheet = sheets.Item(sheetIndex);
                    dynamic views = sheet.DrawingViews;
                    int viewCount = Convert.ToInt32(views.Count, CultureInfo.InvariantCulture);
                    Console.WriteLine("Lap {0}: nézetek={1}", sheetIndex, viewCount);

                    for (int viewIndex = 1; viewIndex <= viewCount; viewIndex++)
                    {
                        dynamic view = views.Item(viewIndex);
                        double minX = 0, minY = 0, maxX = 0, maxY = 0;
                        view.Range(out minX, out minY, out maxX, out maxY);
                        dynamic pairs = view.BreakLinePairs;
                        int pairCount = Convert.ToInt32(pairs.Count, CultureInfo.InvariantCulture);
                        Console.WriteLine("  Nézet {0}: típus={1}; lépték={2}; törött={3}; Range={4},{5}..{6},{7}; töréspárok={8}",
                            viewIndex, ReadValue(() => (string)view.DrawingViewType.ToString()),
                            ReadValue(() => (double)view.ScaleFactor),
                            ReadValue(() => (bool)view.IsBroken), Format(minX), Format(minY), Format(maxX), Format(maxY), pairCount);

                        for (int pairIndex = 1; pairIndex <= pairCount; pairIndex++)
                        {
                            dynamic pair = pairs.Item(pairIndex);
                            Console.WriteLine("    Töréspár {0}: irány={1}; orientáció={2}; xy1={3}; xy2={4}; hézag={5}; típus={6}",
                                pairIndex,
                                ReadValue(() => (string)pair.Direction.ToString()),
                                ReadValue(() => (string)pair.Orientation.ToString()),
                                ReadValue(() => (double)pair.xy1),
                                ReadValue(() => (double)pair.xy2),
                                ReadValue(() => (double)pair.Gap),
                                ReadValue(() => (string)pair.Type.ToString()));
                        }
                    }
                }

                Console.WriteLine("Kiolvasás befejeződött. A program nem módosította és nem mentette a dokumentumot.");
                return 0;
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine(ex.ToString());
                return 1;
            }
            finally
            {
                OleMessageFilter.Revoke();
            }
        }

        private static string ReadValue(Func<string> read)
        {
            try { return read(); }
            catch (Exception ex) { return "<" + ex.GetType().Name + ": " + ex.Message + ">"; }
        }

        private static string ReadValue(Func<double> read)
        {
            try { return Format(read()); }
            catch (Exception ex) { return "<" + ex.GetType().Name + ": " + ex.Message + ">"; }
        }

        private static string ReadValue(Func<bool> read)
        {
            try { return read().ToString(); }
            catch (Exception ex) { return "<" + ex.GetType().Name + ": " + ex.Message + ">"; }
        }

        private static string Format(double value)
        {
            return value.ToString("0.############", CultureInfo.InvariantCulture);
        }
    }
}
