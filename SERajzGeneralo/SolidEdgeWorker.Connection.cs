using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;

namespace SERajzGeneralo
{
    public partial class SolidEdgeWorker
    {
        internal string RunAssemblyReportManagement(List<string> dftPaths, string mainAssemblyPath,
            AssemblyReportTableSettings settings, AssemblyReportManagementAction action,
            Func<IReadOnlyList<string>, string> chooseModel, Func<string, bool> confirmLegacy,
            Action<string, FileProcessingStatus> onStepDone, Func<bool> isCancelled,
            Func<AssemblyReportCacheInfo, bool> useSavedReport)
        {
            OleMessageFilter.Register();
            SolidEdgeFramework.Application application = null;
            try
            {
                if (Thread.CurrentThread.GetApartmentState() != ApartmentState.STA)
                    throw new InvalidOperationException("A DFT-kimutatás kezelése STA szálat igényel.");
                application = ConnectToSolidEdge(log);
                AssemblyReport report = AssemblyReportCache.ReadOrQuery(application, mainAssemblyPath, useSavedReport, log);
                foreach (string dftPath in dftPaths)
                {
                    if (isCancelled()) break;
                    log(ProcessingFilePrefix + Path.GetFileName(dftPath));
                    SolidEdgeDraft.DraftDocument draft = null;
                    bool openedHere = false;
                    try
                    {
                        for (int i = 1; i <= application.Documents.Count; i++)
                        {
                            dynamic document = application.Documents.Item(i);
                            string fullName = document.FullName;
                            if (!string.IsNullOrWhiteSpace(fullName) &&
                                string.Equals(Path.GetFullPath(fullName), Path.GetFullPath(dftPath), StringComparison.OrdinalIgnoreCase))
                            {
                                draft = document as SolidEdgeDraft.DraftDocument;
                                break;
                            }
                        }
                        if (draft == null)
                        {
                            draft = (SolidEdgeDraft.DraftDocument)application.Documents.Open(dftPath);
                            openedHere = true;
                            application.DoIdle();
                        }

                        string tableMessage;
                        var models = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                        foreach (SolidEdgeDraft.ModelLink link in draft.ModelLinks)
                        {
                            string path = link.FileName;
                            if ((AssemblyOccurrence.HasExtension(path, ".par") || AssemblyOccurrence.HasExtension(path, ".psm")) &&
                                Path.IsPathRooted(path))
                                models.Add(AssemblyOccurrence.NormalizePath(path));
                        }
                        if (models.Count == 0)
                            throw new InvalidDataException("A rajz modellhivatkozásai között nem található PAR vagy PSM modell.");
                        string model = models.Count == 1 ? models.Single() : chooseModel(models.OrderBy(path => path, StringComparer.OrdinalIgnoreCase).ToArray());
                        if (model == null)
                        {
                            onStepDone?.Invoke(dftPath, FileProcessingStatus.Warning);
                            continue;
                        }

                        if (action == AssemblyReportManagementAction.ChangeType && !AssemblyReportTable.HasOwnedTable(draft))
                        {
                            tableMessage = "A kimutatás nem készült el: a típusváltáshoz nincs program által létrehozott táblázat a rajzon.";
                            log(Path.GetFileName(dftPath) + " | " + tableMessage);
                            onStepDone?.Invoke(dftPath, FileProcessingStatus.Warning);
                            continue;
                        }

                        tableMessage = AssemblyReportTable.PlaceOrUpdate(draft, draft.ActiveSheet, model, report,
                            settings, confirmLegacy);
                        if (tableMessage == null)
                        {
                            onStepDone?.Invoke(dftPath, FileProcessingStatus.Warning);
                            continue;
                        }

                        if (string.IsNullOrEmpty(tableMessage) ||
                            !tableMessage.StartsWith("A kimutatás nem készült el:", StringComparison.Ordinal))
                        {
                            application.DoIdle();
                            draft.Save();
                            application.DoIdle();
                        }
                        if (!string.IsNullOrWhiteSpace(tableMessage))
                            log(Path.GetFileName(dftPath) + " | " + tableMessage);
                        onStepDone?.Invoke(dftPath, string.IsNullOrWhiteSpace(tableMessage)
                            ? FileProcessingStatus.Exported : FileProcessingStatus.Warning);
                    }
                    catch (Exception ex)
                    {
                        log(FormatProcessingError(dftPath, "RunAssemblyReportManagement", ex));
                        onStepDone?.Invoke(dftPath, FileProcessingStatus.Failed);
                    }
                    finally
                    {
                        if (openedHere && draft != null)
                        {
                            try { draft.Close(false); application.DoIdle(); }
                            catch (Exception ex) { log(FormatProcessingError(dftPath, "DraftDocument.Close", ex)); }
                        }
                    }
                }
                return null;
            }
            catch (Exception ex)
            {
                log(FormatProcessingError(mainAssemblyPath ?? string.Join(", ", dftPaths), nameof(RunAssemblyReportManagement), ex));
                return "A gyártmánykimutatás-kezelési köteg leállt. " + ex.Message;
            }
            finally
            {
                OleMessageFilter.Revoke();
            }
        }

        public void LogAssemblyReport(string mainAssemblyPath)
        {
            WriteAssemblyReport(mainAssemblyPath, ReadAssemblyReport(mainAssemblyPath));
        }

        internal static AssemblyReport ReadAssemblyReport(string mainAssemblyPath, List<string> occurrenceDetails = null)
        {
            OleMessageFilter.Register();
            try
            {
                var application = ConnectToSolidEdge();
                application.DoIdle();
                return AssemblyOccurrenceReader.Read(application, mainAssemblyPath, occurrenceDetails);
            }
            finally
            {
                OleMessageFilter.Revoke();
            }
        }

        internal static string PlaceAssemblyReportOnActiveDraft(string mainAssemblyPath,
            Func<IReadOnlyList<string>, string> chooseModel, Func<string, bool> confirmLegacy)
        {
            OleMessageFilter.Register();
            try
            {
                var application = ConnectToSolidEdge(startIfMissing: false);
                if (!(application.ActiveDocument is SolidEdgeDraft.DraftDocument draft))
                    throw new InvalidOperationException("Nyiss meg és aktiválj egy Solid Edge DFT rajzot.");

                SolidEdgeDraft.Sheet sheet = draft.ActiveSheet;
                var modelPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (SolidEdgeDraft.ModelLink link in draft.ModelLinks)
                {
                    string path = link.FileName;
                    if (AssemblyOccurrence.HasExtension(path, ".par") || AssemblyOccurrence.HasExtension(path, ".psm"))
                        modelPaths.Add(AssemblyOccurrence.NormalizePath(path));
                }
                if (modelPaths.Count == 0)
                    throw new InvalidDataException("Az aktív rajz nem hivatkozik PAR vagy PSM modellre.");

                string model = modelPaths.Count == 1 ? modelPaths.Single() :
                    chooseModel(modelPaths.OrderBy(path => path, StringComparer.OrdinalIgnoreCase).ToArray());
                if (model == null)
                    return null;

                AssemblyReport report = AssemblyReportCache.ReadOrQuery(application, mainAssemblyPath, null, null);
                return AssemblyReportTable.PlaceOrUpdate(draft, sheet, model, report, confirmLegacy);
            }
            finally
            {
                OleMessageFilter.Revoke();
            }
        }

        private void LogAssemblyReport(SolidEdgeFramework.Application application, string mainAssemblyPath)
        {
            WriteAssemblyReport(mainAssemblyPath, AssemblyOccurrenceReader.Read(application, mainAssemblyPath));
        }

        private void WriteAssemblyReport(string mainAssemblyPath, AssemblyReport report)
        {
            var lines = report.GetDiagnosticLines().ToList();
            log($"Elem–gyártmány kimutatás: {mainAssemblyPath}");
            foreach (string line in lines)
                log(line);
        }
        private static SolidEdgeFramework.Application ConnectToSolidEdge(Action<string> log = null, bool startIfMissing = true)
        {
            try
            {
                log?.Invoke("Kapcsolódás a futó Solid Edge-hez...");
                return (SolidEdgeFramework.Application)Marshal.GetActiveObject("SolidEdge.Application");
            }
            catch (COMException ex) when (!startIfMissing && ex.ErrorCode == unchecked((int)0x800401E3))
            {
                throw new InvalidOperationException("A Solid Edge nem fut. Nyiss meg benne egy DFT rajzot.", ex);
            }
            catch when (startIfMissing)
            {
                log?.Invoke("Solid Edge indítása a háttérben...");
                Type t = Type.GetTypeFromProgID("SolidEdge.Application");
                var app = (SolidEdgeFramework.Application)Activator.CreateInstance(t);
                app.Visible = true;
                return app;
            }
        }
    }
}
