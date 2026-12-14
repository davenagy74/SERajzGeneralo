using System;
using System.Collections.Generic;
using System.IO;

namespace SERajzGeneralo
{
    public enum WorkMode { Lemez, Elem, Gyartmany }

    internal enum FileProcessingStatus { Pending, Generated, Exported, Warning, Failed }

    public partial class SolidEdgeWorker
    {
        internal const string ProcessingFilePrefix = "Feldolgozás: ";
        private readonly Action<string> log;

        public SolidEdgeWorker(Action<string> logger)
        {
            this.log = logger;
        }
        public void RunBatch(List<string> files, string templatePath, WorkMode mode, Action<string, bool> onStepDone, Func<bool> isCancelled)
        {
            RunBatch(files, templatePath, mode, onStepDone, isCancelled, null);
        }

        public void RunBatch(List<string> files, string templatePath, WorkMode mode, Action<string, bool> onStepDone,
            Func<bool> isCancelled, string mainAssemblyPath)
        {
            RunBatch(files, templatePath, mode,
                (path, status) => onStepDone?.Invoke(path, status != FileProcessingStatus.Failed),
                isCancelled, mainAssemblyPath, DrawingReportMode.None);
        }

        internal string RunBatch(List<string> files, string templatePath, WorkMode mode,
            Action<string, FileProcessingStatus> onStepDone,
            Func<bool> isCancelled, string mainAssemblyPath, DrawingReportMode reportMode,
            Func<AssemblyReportCacheInfo, bool> useSavedReport = null)
        {
            OleMessageFilter.Register();
            SolidEdgeFramework.Application seApp = null;

            try
            {
                seApp = ConnectToSolidEdge(log);
                seApp.DisplayAlerts = false;
                AssemblyReport assemblyReport = null;
                if ((mode == WorkMode.Lemez || mode == WorkMode.Elem) && reportMode != DrawingReportMode.None)
                {
                    try
                    {
                        assemblyReport = AssemblyReportCache.ReadOrQuery(seApp, mainAssemblyPath, useSavedReport, log);
                    }
                    catch (Exception ex)
                    {
                        string error = $"A fő összeállítás bejárása sikertelen. A rajzgenerálás nem indult el.{Environment.NewLine}{ex.Message}";
                        log(FormatProcessingError(mainAssemblyPath, $"{nameof(RunBatch)} / {nameof(AssemblyOccurrenceReader.Read)}", ex));
                        return error;
                    }
                }
                else if (mode == WorkMode.Elem && !string.IsNullOrWhiteSpace(mainAssemblyPath))
                    LogAssemblyReport(seApp, mainAssemblyPath);
                foreach (string filePath in files)
                {
                    if (isCancelled())
                    {
                        log(">>> A felhasználó leállította a folyamatot.");
                        break;
                    }

                    log(ProcessingFilePrefix + Path.GetFileName(filePath));
                    FileProcessingStatus status;
                    try
                    {
                        status = ProcessSingleFile(seApp, filePath, templatePath, mode, assemblyReport, reportMode)
                            ? FileProcessingStatus.Warning : FileProcessingStatus.Generated;
                    }
                    catch (Exception ex)
                    {
                        log(FormatProcessingError(filePath, nameof(ProcessSingleFile), ex));
                        status = FileProcessingStatus.Failed;
                    }
                    onStepDone?.Invoke(filePath, status);
                }
            }
            catch (Exception ex)
            {
                log(FormatProcessingError(mainAssemblyPath ?? templatePath, nameof(RunBatch), ex));
                return $"A rajzgenerálási köteg leállt. {ex.Message}";
            }
            finally
            {
                if (seApp != null) seApp.DisplayAlerts = true;
                OleMessageFilter.Revoke();
            }
            return null;
        }
        private bool ProcessSingleFile(SolidEdgeFramework.Application seApp, string filePath, string templatePath, WorkMode mode,
            AssemblyReport assemblyReport, DrawingReportMode reportMode)
        {
            string fileName = Path.GetFileName(filePath);
            int bestViewOrientation = 5;
            bool rotateMainView = false;
            SectionGeometryResult sectionGeometry = null;
            double[] dimsMm = new double[] { 100, 100, 10 };
            bool propertyWarning = false;

            if (mode == WorkMode.Lemez || mode == WorkMode.Elem)
            {
                string operation = "Documents.Open";
                dynamic partDoc = null;
                try
                {
                    partDoc = seApp.Documents.Open(filePath);
                    operation = "Application.DoIdle";
                    seApp.DoIdle();

                    operation = nameof(AnalyzeGeometry);
                    AnalyzeGeometry(partDoc, filePath, mode, out dimsMm, out bestViewOrientation, out rotateMainView, out sectionGeometry);

                    int hossz = (int)Math.Round(dimsMm[0]);
                    int szel = (int)Math.Round(dimsMm[1]);
                    int vast = (int)Math.Round(dimsMm[2]);

                    operation = nameof(WriteCommentProperty);
                    string newComment = WriteCommentProperty(partDoc, mode, hossz, szel, vast, filePath, out propertyWarning);
                    operation = "Modell.Save";
                    partDoc.Save();
                    operation = "Application.DoIdle";
                    seApp.DoIdle();

                    log($"{fileName} -> Adatlap: '{newComment}' (Méret: {hossz}x{szel}x{vast} mm)");
                }
                catch (Exception ex)
                {
                    ex.Data["SolidEdgeOperation"] = $"{nameof(ProcessSingleFile)} / {operation}";
                    throw;
                }
                finally
                {
                    if (partDoc != null)
                    {
                        partDoc.Close(false);
                        seApp.DoIdle();
                    }
                }
            }
            else
            {
                log($"{fileName} -> Gyártmány rajz készítése...");
            }

            bool drawingWarning = CreateDrawing(seApp, filePath, templatePath, mode, bestViewOrientation, rotateMainView,
                dimsMm, sectionGeometry, assemblyReport, reportMode);
            return propertyWarning || drawingWarning;
        }

        internal static string FormatProcessingError(string path, string method, Exception exception)
        {
            string operation = exception.Data["SolidEdgeOperation"] as string ?? method;
            return $"HIBA – Fájl: {path} | Metódus: {operation} | " +
                $"Kivétel: {exception.GetType().FullName} | HRESULT: 0x{exception.HResult:X8}" +
                Environment.NewLine + exception;
        }
    }
}
