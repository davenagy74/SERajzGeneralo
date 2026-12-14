using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace SERajzGeneralo
{
    public partial class SolidEdgeWorker
    {
        public void RunUpdateAndExport(List<string> dftFiles, Action<string, bool> onStepDone, Func<bool> isCancelled)
        {
            RunUpdateAndExportWithStatus(dftFiles,
                (path, status) => onStepDone?.Invoke(path, status != FileProcessingStatus.Failed), isCancelled);
        }

        internal string RunUpdateAndExportWithStatus(List<string> dftFiles, Action<string, FileProcessingStatus> onStepDone,
            Func<bool> isCancelled)
        {
            return RunUpdateAndExportWithStatus(dftFiles, onStepDone, isCancelled, null, false, null);
        }

        internal string RunUpdateAndExportWithStatus(List<string> dftFiles, Action<string, FileProcessingStatus> onStepDone,
            Func<bool> isCancelled, string mainAssemblyPath, bool refreshReport,
            Func<AssemblyReportCacheInfo, bool> useSavedReport)
        {
            OleMessageFilter.Register();
            SolidEdgeFramework.Application seApp = null;

            try
            {
                seApp = ConnectToSolidEdge(log);
                seApp.DisplayAlerts = false;
                AssemblyReport report = null;
                if (refreshReport)
                {
                    if (!AssemblyOccurrence.HasExtension(mainAssemblyPath, ".asm") || !File.Exists(mainAssemblyPath))
                        throw new InvalidOperationException("A kimutatás frissítéséhez válassz létező fő ASM összeállítást.");
                    report = AssemblyReportCache.ReadOrQuery(seApp, mainAssemblyPath, useSavedReport, log);
                }
                foreach (string dftPath in dftFiles)
                {
                    if (isCancelled())
                    {
                        log(">>> A felhasználó leállította a folyamatot.");
                        break;
                    }

                    string fileName = Path.GetFileName(dftPath);
                    log(ProcessingFilePrefix + fileName);
                    FileProcessingStatus status;
                    try
                    {
                        bool warning = UpdateAndExportDrawing(seApp, dftPath, report, refreshReport);
                        status = warning ? FileProcessingStatus.Warning : FileProcessingStatus.Exported;
                        log($"{fileName} -> PDF + DWG mentve" + (warning ? " (a frissítés figyelmeztetésekkel futott)." : ", a rajz frissítve."));
                    }
                    catch (Exception ex)
                    {
                        log(FormatProcessingError(dftPath, nameof(UpdateAndExportDrawing), ex));
                        status = FileProcessingStatus.Failed;
                    }
                    onStepDone?.Invoke(dftPath, status);
                }
            }
            catch (Exception ex)
            {
                log(FormatProcessingError(string.Join(", ", dftFiles), nameof(RunUpdateAndExport), ex));
                return $"Az exportköteg leállt. {ex.Message}";
            }
            finally
            {
                if (seApp != null) seApp.DisplayAlerts = true;
                OleMessageFilter.Revoke();
            }
            return null;
        }

        private bool UpdateAndExportDrawing(SolidEdgeFramework.Application seApp, string dftPath,
            AssemblyReport report, bool refreshReport)
        {
            SolidEdgeDraft.DraftDocument draftDoc = null;
            bool warning = false;
            string operation = "Documents.Open";
            try
            {
                draftDoc = (SolidEdgeDraft.DraftDocument)seApp.Documents.Open(dftPath);
                seApp.DoIdle();

                try { draftDoc.UpdatePropertyTextDisplay(); }
                catch (Exception ex)
                {
                    warning = true;
                    log(FormatProcessingError(dftPath, "DraftDocument.UpdatePropertyTextDisplay", ex));
                }

                foreach (SolidEdgeDraft.Sheet sheet in draftDoc.Sheets)
                {
                    foreach (SolidEdgeDraft.DrawingView dv in sheet.DrawingViews)
                    {
                        try { dv.Update(); }
                        catch (Exception ex)
                        {
                            warning = true;
                            log(FormatProcessingError(dftPath, "DrawingView.Update", ex));
                        }
                    }
                }
                try { draftDoc.UpdatePropertyTextDisplay(); }
                catch (Exception ex)
                {
                    warning = true;
                    log(FormatProcessingError(dftPath, "DraftDocument.UpdatePropertyTextDisplay", ex));
                }

                if (refreshReport)
                {
                    var models = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    foreach (SolidEdgeDraft.ModelLink link in draftDoc.ModelLinks)
                    {
                        string model = link.FileName;
                        if ((AssemblyOccurrence.HasExtension(model, ".par") || AssemblyOccurrence.HasExtension(model, ".psm")) &&
                            Path.IsPathRooted(model))
                            models.Add(AssemblyOccurrence.NormalizePath(model));
                    }
                    if (models.Count == 1)
                    {
                        var settings = new AssemblyReportTableSettings { Mode = AssemblyReportTable.GetExistingMode(draftDoc) };
                        string tableMessage = AssemblyReportTable.PlaceOrUpdate(draftDoc, draftDoc.ActiveSheet,
                            models.Single(), report, settings, _ => false);
                        if (!string.IsNullOrWhiteSpace(tableMessage))
                        {
                            warning = true;
                            log(Path.GetFileName(dftPath) + " | kimutatásfrissítés: " + tableMessage);
                        }
                    }
                    else
                    {
                        warning = true;
                        log(Path.GetFileName(dftPath) + " | kimutatásfrissítés kihagyva: a rajz PAR/PSM modellhivatkozása nem egyértelmű.");
                    }
                }

                operation = "DraftDocument.Save";
                seApp.DoIdle();
                draftDoc.Save();
                seApp.DoIdle();

                // PDF
                operation = "DraftDocument.SaveAs (PDF)";
                string pdfPath = Path.ChangeExtension(dftPath, ".pdf");
                if (File.Exists(pdfPath)) File.Delete(pdfPath);
                draftDoc.SaveAs(pdfPath);
                seApp.DoIdle();

                // DWG
                operation = "DraftDocument.SaveAs (DWG)";
                string dwgPath = Path.ChangeExtension(dftPath, ".dwg");
                if (File.Exists(dwgPath)) File.Delete(dwgPath);
                draftDoc.SaveAs(dwgPath);
                seApp.DoIdle();
                return warning;
            }
            catch (Exception ex)
            {
                ex.Data["SolidEdgeOperation"] = $"{nameof(UpdateAndExportDrawing)} / {operation}";
                throw;
            }
            finally
            {
                if (draftDoc != null)
                {
                    draftDoc.Close(false);
                    seApp.DoIdle();
                }
            }
        }
    }
}
