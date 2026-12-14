using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace SERajzGeneralo
{
    public partial class SolidEdgeWorker
    {
        // Experimental view breaks are unavailable in release IV.
        private static readonly bool ExperimentalViewBreaksEnabled = false;

        private string ScaleToString(double scaleFactor)
        {
            if (scaleFactor >= 1.0)
            {
                int ratio = (int)Math.Round(scaleFactor);
                return $"{ratio}:1";
            }
            else
            {
                int ratio = (int)Math.Round(1.0 / scaleFactor);
                return $"1:{ratio}";
            }
        }
        private class DimAnchor
        {
            public object Reference;
            public double X;
            public double Y;
        }

        private bool CreateDrawing(SolidEdgeFramework.Application seApp, string modelPath, string templatePath, WorkMode mode,
            int viewOrientation, bool rotateMainView, double[] dimsMm, SectionGeometryResult sectionGeometry, AssemblyReport assemblyReport,
            DrawingReportMode reportMode)
        {
            SolidEdgeDraft.DraftDocument draftDoc = null;
            string operation = "Documents.Add";
            bool dimensionWarning = false;
            try
            {
                draftDoc = (SolidEdgeDraft.DraftDocument)seApp.Documents.Add("SolidEdge.DraftDocument", templatePath);
                seApp.DoIdle();

                SolidEdgeDraft.Sheet sheet = draftDoc.ActiveSheet;
                operation = "ModelLinks.Add";
                SolidEdgeDraft.ModelLink modelLink = draftDoc.ModelLinks.Add(modelPath);
                SolidEdgeDraft.DrawingViews views = sheet.DrawingViews;

                bool isAssembly = Path.GetExtension(modelPath).Equals(".asm", StringComparison.OrdinalIgnoreCase);
                SolidEdgeDraft.ViewOrientationConstants orient = (SolidEdgeDraft.ViewOrientationConstants)viewOrientation;

                double mainX = 0.095;
                double mainY = (mode == WorkMode.Elem) ? 0.085 : 0.130;

                double w1 = dimsMm[0] / 1000.0;
                double h1 = dimsMm[1] / 1000.0;

                double targetMaxW = 0.130;
                double targetMaxH = (mode == WorkMode.Elem) ? 0.045 : 0.085;
                double rawScale = Math.Min(targetMaxW / Math.Max(w1, 0.001), targetMaxH / Math.Max(h1, 0.001));

                double[] standardScales = { 1.0, 0.5, 0.2, 0.1, 0.05, 0.04, 0.02, 0.01 };
                double chosenScale = 0.01;
                foreach (double s in standardScales)
                {
                    if (s <= rawScale + 1e-12) { chosenScale = s; break; }
                }

                double fallbackScale = chosenScale;
                double fallbackMainX = mainX;
                List<SectionStationInterval> plannedSectionBreaks = new List<SectionStationInterval>();
                double optimizedGroupWidth = 0.0;
                if (ExperimentalViewBreaksEnabled && mode == WorkMode.Elem && sectionGeometry != null &&
                    sectionGeometry.MaxStation > sectionGeometry.MinStation)
                {
                    try
                    {
                        double sheetWidth = Convert.ToDouble(((dynamic)sheet.SheetSetup).SheetWidth);
                        double sheetHeight = Convert.ToDouble(((dynamic)sheet.SheetSetup).SheetHeight);
                        double[] sectionScales = { 1.0, 0.5, 0.2, 0.1, 0.05, 0.04, 0.02, 0.01 };
                        IEnumerable<SectionStationInterval> protectedIntervals = sectionGeometry.ProtectedStationIntervals;
                        if (!sectionGeometry.BreakAnalysisReliable)
                        {
                            protectedIntervals = new[] { new SectionStationInterval
                                { Start = sectionGeometry.MinStation, End = sectionGeometry.MaxStation } };
                            dimensionWarning = true;
                            log($"{Path.GetFileName(modelPath)} -> FIGYELMEZTETÉS: a szelvényél-geometria bejárása hiányos; automatikus nézettörés nem készül.");
                        }
                        SectionBreakPlanner.ScaleChoice choice = SectionBreakPlanner.ChooseScale(
                            sectionGeometry.MinStation, sectionGeometry.MaxStation,
                            protectedIntervals,
                            sectionGeometry.WidthMm, sectionGeometry.HeightMm, sectionGeometry.RequiresTopView,
                            sheetWidth, sheetHeight, assemblyReport != null, sectionScales, 0.005, 0.025);
                        if (choice != null)
                        {
                            chosenScale = choice.Scale;
                            plannedSectionBreaks = choice.Breaks;
                            optimizedGroupWidth = choice.AvailableGroupWidth;
                            if (choice.UnbrokenFallback)
                            {
                                dimensionWarning = true;
                                log($"{Path.GetFileName(modelPath)} -> FIGYELMEZTETÉS: a nagyobb léptékhez nem találtam megfelelő biztonságos törési szakaszt; kisebb, töretlen nézet készült.");
                            }
                            double fullLength = sectionGeometry.MaxStation - sectionGeometry.MinStation;
                            double removedLength = plannedSectionBreaks.Sum(b => b.End - b.Start);
                            double displayedLength = Math.Max(0.0, fullLength - removedLength) * chosenScale +
                                plannedSectionBreaks.Count * 0.005;
                            double groupWidth = displayedLength + sectionGeometry.WidthMm / 1000.0 * chosenScale + 0.008;
                            mainX = Math.Max(0.030, (optimizedGroupWidth - groupWidth) / 2.0 + displayedLength / 2.0);
                            log($"{Path.GetFileName(modelPath)} -> Intelligens szelvényelrendezés: lépték {ScaleToString(chosenScale)}, biztonságos töréspárok={plannedSectionBreaks.Count}, nézetcsoport szélesség={groupWidth * 1000.0:0.##} mm.");
                        }
                        else
                        {
                            dimensionWarning = true;
                            log($"{Path.GetFileName(modelPath)} -> FIGYELMEZTETÉS: a rajzlap- és nézetméretekből nem választható biztonságos lépték; a meglévő léptékválasztás marad.");
                        }
                    }
                    catch (Exception ex)
                    {
                        dimensionWarning = true;
                        log(FormatProcessingError(modelPath, "Szelvénylépték és biztonságos nézettörés tervezése", ex));
                    }
                }
                else if (ExperimentalViewBreaksEnabled && mode == WorkMode.Elem)
                {
                    dimensionWarning = true;
                    log($"{Path.GetFileName(modelPath)} -> FIGYELMEZTETÉS: a szelvény tengelyei nem határozhatók meg megbízhatóan; az alapértelmezett nézet- és léptékbeállítás marad.");
                }

                SolidEdgeDraft.DrawingView mainView;
                operation = isAssembly ? "DrawingViews.AddAssemblyView" : "DrawingViews.AddPartView";
                if (isAssembly)
                    mainView = views.AddAssemblyView(modelLink, orient, chosenScale, mainX, mainY, SolidEdgeDraft.AssemblyDrawingViewTypeConstants.seAssemblyDesignedView);
                else
                    mainView = views.AddPartView(modelLink, orient, chosenScale, mainX, mainY, SolidEdgeDraft.PartDrawingViewTypeConstants.sePartDesignedView);

                operation = "Főnézet beállítása";
                mainView.ScaleFactor = chosenScale;

                if (mode == WorkMode.Lemez)
                {
                    mainView.Range(out double vminX, out double vminY, out double vmaxX, out double vmaxY);
                    if ((vmaxY - vminY) > (vmaxX - vminX) * 1.05)
                    {
                        try { ((dynamic)mainView).RotationAngle = Math.PI / 2.0; } catch { }
                    }
                }
                else if (rotateMainView)
                {
                    try { ((dynamic)mainView).RotationAngle = Math.PI / 2.0; }
                    catch (Exception ex)
                    {
                        if (mode == WorkMode.Elem)
                        {
                            dimensionWarning = true;
                            log(FormatProcessingError(modelPath, "Főnézet RotationAngle beállítása", ex));
                        }
                    }
                }

                mainView.SetOrigin(mainX, mainY);
                try { mainView.Update(); }
                catch (Exception ex)
                {
                    if (mode == WorkMode.Elem)
                    {
                        dimensionWarning = true;
                        log(FormatProcessingError(modelPath, "Főnézet frissítése", ex));
                    }
                }

                if (mode == WorkMode.Elem && sectionGeometry != null)
                    EnsureLongAxisIsHorizontal(mainView, sectionGeometry, dimsMm[0], chosenScale, modelPath, ref dimensionWarning);

                seApp.DoIdle();

                log($"{Path.GetFileName(modelPath)} -> Lépték: {ScaleToString(chosenScale)}");

                operation = "DrawingViews.AddByFold";
                double sideX = 0.240;
                double topY = 0.165;
                if (mode == WorkMode.Elem && sectionGeometry != null)
                {
                    try
                    {
                        mainView.Range(out double minViewX, out double minViewY, out double maxViewX, out double maxViewY);
                        double crossWidthOnSheet = sectionGeometry.WidthMm / 1000.0 * chosenScale;
                        sideX = maxViewX + 0.008 + crossWidthOnSheet / 2.0;
                        topY = maxViewY + 0.008 + crossWidthOnSheet / 2.0;
                    }
                    catch (Exception ex)
                    {
                        log(FormatProcessingError(modelPath, "Szelvény nézetek közeli elhelyezése", ex));
                    }
                }
                SolidEdgeDraft.DrawingView sideView = views.AddByFold(mainView, SolidEdgeDraft.FoldTypeConstants.igFoldRight, sideX, mainY);
                if (mode == WorkMode.Elem)
                {
                    sideView.Update();
                    EnsureSectionViewRoles(ref mainView, ref sideView, sectionGeometry, dimsMm[0], chosenScale,
                        mainX, mainY, modelPath, ref dimensionWarning);
                    mainView.Range(out _, out _, out double correctedMainMaxX, out double correctedMainMaxY);
                    sideView.Range(out double correctedSideMinX, out _, out _, out _);
                    double correctedWidth = sectionGeometry == null ? 0.0 : sectionGeometry.WidthMm / 1000.0 * chosenScale;
                    sideX = correctedMainMaxX + 0.008 + correctedWidth / 2.0;
                    topY = correctedMainMaxY + 0.008 + correctedWidth / 2.0;
                    if (sectionGeometry != null && correctedSideMinX < correctedMainMaxX + 0.008)
                    {
                        sideView.SetOrigin(sideX, mainY);
                        sideView.Update();
                    }
                    if (!EnsureFoldedViewOutside(mainView, sideView, sideX, mainY, horizontal: true,
                        modelPath, "keresztmetszeti nézet", ref dimensionWarning))
                        dimensionWarning = true;
                    LogSectionViewMetrics(mainView, sideView, sectionGeometry, chosenScale, modelPath, ref dimensionWarning);
                }

                SolidEdgeDraft.DrawingView topView = null;
                if (mode == WorkMode.Elem && sectionGeometry != null && sectionGeometry.RequiresTopView)
                {
                    topView = views.AddByFold(mainView, SolidEdgeDraft.FoldTypeConstants.igFoldUp, mainX, topY);
                    topView.Update();
                    if (!EnsureFoldedViewOutside(mainView, topView, mainX, topY, horizontal: false,
                        modelPath, "felülnézet", ref dimensionWarning))
                        dimensionWarning = true;
                }
                else if (mode == WorkMode.Gyartmany)
                {
                    topView = views.AddByFold(mainView, SolidEdgeDraft.FoldTypeConstants.igFoldDown, mainX, 0.045);
                }

                if (ExperimentalViewBreaksEnabled && mode == WorkMode.Elem && sectionGeometry != null)
                {
                    bool breaksApplied = plannedSectionBreaks.Count == 0;
                    bool breakRollbackComplete = true;
                    if (plannedSectionBreaks.Count > 0)
                    {
                        operation = "Natív szelvény-nézettörés létrehozása";
                        breaksApplied = ApplySectionBreaks(mainView, topView, plannedSectionBreaks,
                            sectionGeometry, modelPath, ref dimensionWarning, out breakRollbackComplete);
                    }
                    if (breaksApplied && optimizedGroupWidth > 0.0)
                        CenterSectionViews(mainView, sideView, topView, optimizedGroupWidth, modelPath, ref dimensionWarning);
                    else if (!breaksApplied)
                    {
                        operation = "Nézettörés utáni töretlen visszaállítás";
                        if (!breakRollbackComplete || !RestoreUnbrokenSectionViews(mainView, sideView, topView,
                            fallbackScale, fallbackMainX, mainY, sectionGeometry, sheet, modelPath))
                            throw new InvalidOperationException("A nézettörés sikertelen, és az eredeti töretlen nézet biztonságos visszaállítása sem igazolható. A rajz mentése megszakadt.");
                        chosenScale = fallbackScale;
                        dimensionWarning = true;
                        log($"{Path.GetFileName(modelPath)} -> FIGYELMEZTETÉS: a natív nézettörés nem jött létre; az eredeti {ScaleToString(fallbackScale)} töretlen nézet visszaállítva.");
                    }
                }

                // Részletes méretezés: Furatok + Letörések + 3 irányú összméret
                operation = nameof(DimensionViewComplete);
                if (mode == WorkMode.Lemez || mode == WorkMode.Elem)
                {
                    UpdateDimensionView(mainView, mode, modelPath, "hossznézet frissítése", ref dimensionWarning);
                    UpdateDimensionView(sideView, mode, modelPath, "keresztmetszeti nézet frissítése", ref dimensionWarning);
                    if (topView != null)
                        UpdateDimensionView(topView, mode, modelPath, "felülnézet frissítése", ref dimensionWarning);

                    // 1. Főnézet, szükség esetén felülnézet, majd keresztmetszet méretezése
                    if (mode == WorkMode.Lemez)
                        PlateDimensioner.Apply(sheet, mainView, sideView, modelPath, log,
                            (path, method, exception) => FormatProcessingError(path, method, exception), ref dimensionWarning);
                    else
                    {
                        SectionDimensioner.Apply(sheet, mainView, sideView, topView, modelPath, log, ref dimensionWarning);
                    }
                }

                try { mainView.Update(); } catch { }
                operation = "Rajzpecsét léptékének beállítása és szövegfrissítése";
                try
                {
                    sheet.SheetSetup.DrawingViewForSheetScale = mainView;
                    draftDoc.UpdatePropertyTextDisplay();
                }
                catch (Exception ex)
                {
                    dimensionWarning = true;
                    log(FormatProcessingError(modelPath, operation, ex));
                }

                string tableIssue = null;
                if (assemblyReport != null)
                {
                    operation = $"{nameof(AssemblyReportTable)}.{nameof(AssemblyReportTable.Add)}";
                    int originalTables = draftDoc.Tables.Count;
                    int originalSheets = draftDoc.Sheets.Count;
                    try
                    {
                        tableIssue = AssemblyReportTable.Add(draftDoc, sheet, modelPath, assemblyReport, reportMode);
                    }
                    catch (Exception ex) when (!(ex is AggregateException) && draftDoc.Tables.Count == originalTables &&
                        draftDoc.Sheets.Count == originalSheets)
                    {
                        log(FormatProcessingError(modelPath, operation, ex));
                        tableIssue = "A rajz a táblázat hibája miatt gyártmánykimutatás nélkül készült el.";
                    }
                }

                operation = "DraftDocument.SaveAs";
                string dftPath = Path.ChangeExtension(modelPath, ".dft");
                if (File.Exists(dftPath)) File.Delete(dftPath);
                draftDoc.SaveAs(dftPath);
                seApp.DoIdle();
                if (!string.IsNullOrEmpty(tableIssue))
                    log($"{Path.GetFileName(modelPath)} -> Gyártmánykimutatás: {tableIssue}");
                return dimensionWarning || !string.IsNullOrEmpty(tableIssue);
            }
            catch (Exception ex)
            {
                ex.Data["SolidEdgeOperation"] = $"{nameof(CreateDrawing)} / {operation}";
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

        private bool ApplySectionBreaks(SolidEdgeDraft.DrawingView longView, SolidEdgeDraft.DrawingView topView,
            List<SectionStationInterval> intervals, SectionGeometryResult sectionGeometry,
            string modelPath, ref bool warning, out bool rollbackComplete)
        {
            rollbackComplete = true;
            var viewStates = new List<Tuple<SolidEdgeDraft.DrawingView, string, int, bool>>();
            var created = new List<Tuple<SolidEdgeDraft.DrawingView, SolidEdgeDraft.BreakLinePair>>();
            try
            {
                longView.Range(out double longMinX, out _, out double longMaxX, out _);
                double longWidth = longMaxX - longMinX;
                if (longWidth <= 0.0) throw new InvalidOperationException("A hossznézet vetületi szélessége nem pozitív.");

                double topMinX = 0.0, topWidth = 0.0;
                if (topView != null)
                {
                    topView.Range(out topMinX, out _, out double topMaxX, out _);
                    topWidth = topMaxX - topMinX;
                    if (topWidth <= 0.0) throw new InvalidOperationException("A felülnézet vetületi szélessége nem pozitív.");
                    double alignmentTolerance = Math.Max(0.002, longWidth * 0.02);
                    if (Math.Abs(topWidth - longWidth) > alignmentTolerance ||
                        Math.Abs((topMinX + topWidth / 2.0) - (longMinX + longWidth / 2.0)) > alignmentTolerance)
                        throw new InvalidOperationException("A felülnézet nincs a hossznézettel vízszintesen összehangolva; a törés mindkét nézeten nem állítható be biztonságosan.");
                }

                var views = new List<SolidEdgeDraft.DrawingView>
                {
                    longView
                };
                if (topView != null) views.Add(topView);

                foreach (SolidEdgeDraft.DrawingView view in views)
                {
                    SolidEdgeDraft.BreakLinePairs collection = view.BreakLinePairs;
                    viewStates.Add(Tuple.Create(view, ReferenceEquals(view, longView) ? "hossznézet" : "felülnézet",
                        collection.Count, view.DisplayBreakLinesInBrokenState));
                }

                double minStation = sectionGeometry.MinStation;
                double maxStation = sectionGeometry.MaxStation;
                double stationSpan = maxStation - minStation;
                if (stationSpan <= 0.0) throw new InvalidOperationException("A szelvény állomástartománya nem pozitív.");
                foreach (Tuple<SolidEdgeDraft.DrawingView, string, int, bool> viewState in viewStates)
                {
                    SolidEdgeDraft.DrawingView view = viewState.Item1;
                    string role = viewState.Item2;
                    double viewMinX, viewMinY, viewMaxX, viewMaxY;
                    view.Range(out viewMinX, out viewMinY, out viewMaxX, out viewMaxY);
                    view.GetOrigin(out double viewOriginX, out double viewOriginY);
                    double scale = view.ScaleFactor;
                    bool stationDirectionReversed = IsStationDirectionReversed(view, sectionGeometry);
                    SolidEdgeDraft.BreakLinePairs pairs = view.BreakLinePairs;
                    foreach (SectionStationInterval interval in intervals)
                    {
                        double station1 = interval.Start;
                        double station2 = interval.End;
                        double[] model1 = GetStationPoint(sectionGeometry, station1);
                        double[] model2 = GetStationPoint(sectionGeometry, station2);
                        view.ModelToView(model1[0], model1[1], model1[2], out double x1, out double y1);
                        view.ModelToView(model2[0], model2[1], model2[2], out double x2, out double y2);
                        view.ViewToSheet(x1, y1, out double sheetX1, out double sheetY1);
                        view.ViewToSheet(x2, y2, out double sheetX2, out double sheetY2);
                        if (Math.Abs(x2 - x1) <= 1e-8)
                            throw new InvalidOperationException("A modellállomások nézetkoordinátái nem választanak el törési pozíciókat.");
                        double apiX1 = Math.Min(x1, x2) * scale;
                        double apiX2 = Math.Max(x1, x2) * scale;

                        int beforeCount = pairs.Count;
                        log($"NÉZETTÖRÉS ELŐTTE | Fájl: {Path.GetFileName(modelPath)} | Szerep: {role} | Típus: {view.DrawingViewType} | " +
                            $"Lépték: {scale:0.#####} | Nézetorigó: ({viewOriginX:0.######},{viewOriginY:0.######}) m | " +
                            $"Nézettartomány: X={viewMinX:0.######}..{viewMaxX:0.######}, Y={viewMinY:0.######}..{viewMaxY:0.######} m | " +
                            $"Modellhossz: {stationSpan:0.######} m | Biztonságos állomás: {interval.Start:0.######}..{interval.End:0.######} m | " +
                            $"Tengelyirány fordított={stationDirectionReversed} | " +
                            $"Számított nézetkoordináta: ({x1:0.######},{y1:0.######})..({x2:0.######},{y2:0.######}) m | " +
                            $"Rajzlap-koordináta: ({sheetX1:0.######},{sheetY1:0.######})..({sheetX2:0.######},{sheetY2:0.######}) m | " +
                            $"API xy1={apiX1:0.######}, xy2={apiX2:0.######} (ModelToView × ScaleFactor, nézethelyi; rajzlaporigó nélkül) | " +
                            $"Irány=Vertical(0), orientáció=Default(0) | Count előtte={beforeCount}.");

                        SolidEdgeDraft.BreakLinePair pair = pairs.AddWithBreakAxis(
                            SolidEdgeDraft.BreakLinePairDirConstants.igBreakLinePairDirConstants_Vertical,
                            SolidEdgeDraft.BreakLinePairOrientConstants.igBreakLinePairOrientConstants_Default,
                            apiX1, apiX2);
                        int afterCount = pairs.Count;
                        log($"NÉZETTÖRÉS UTÁNA | Fájl: {Path.GetFileName(modelPath)} | Szerep: {role} | " +
                            $"Count előtte={beforeCount}, utána={afterCount} | Visszakapott objektum={(pair == null ? "null" : "nem null")}" +
                            (pair == null ? string.Empty : $" | Irány={pair.Direction}, orientáció={pair.Orientation}, xy1={pair.xy1:0.######}, xy2={pair.xy2:0.######}, hézag={pair.Gap:0.######}, típus={pair.Type}"));

                        if (pair != null) created.Add(Tuple.Create(view, pair));
                        else if (afterCount > beforeCount)
                        {
                            for (int itemIndex = beforeCount + 1; itemIndex <= afterCount; itemIndex++)
                            {
                                SolidEdgeDraft.BreakLinePair discovered = pairs.Item(itemIndex);
                                if (discovered != null) created.Add(Tuple.Create(view, discovered));
                            }
                        }

                        if (pair == null)
                            throw new InvalidOperationException($"Az AddWithBreakAxis null objektumot adott vissza (Count {beforeCount} → {afterCount}); a részleges töréspárokat visszaállítom.");
                        if (afterCount <= beforeCount)
                            throw new InvalidOperationException($"Az AddWithBreakAxis objektumot adott vissza, de a gyűjtemény nem növekedett (Count {beforeCount} → {afterCount}).");

                        pair.Gap = 0.005;
                        pair.Type = SolidEdgeDraft.BreakLinePairTypeConstants.igBreakLinePairTypeConstants_LongBreak;
                    }
                }

                longView.DisplayBreakLinesInBrokenState = true;
                if (topView != null) topView.DisplayBreakLinesInBrokenState = true;
                longView.Update();
                if (topView != null) topView.Update();
                if (!longView.IsBroken || (topView != null && !topView.IsBroken))
                    throw new InvalidOperationException("A töréspárok megjelentek a gyűjteményben, de a nézet nem váltott törött állapotba.");
                log($"{Path.GetFileName(modelPath)} -> Natív nézettörés alkalmazva a hossznézeten" +
                    (topView == null ? "." : " és az igazított felülnézeten."));
                return true;
            }
            catch (Exception ex)
            {
                bool cleanupSucceeded = true;
                foreach (Tuple<SolidEdgeDraft.DrawingView, string, int, bool> state in viewStates)
                {
                    try
                    {
                        SolidEdgeDraft.BreakLinePairs collection = state.Item1.BreakLinePairs;
                        foreach (Tuple<SolidEdgeDraft.DrawingView, SolidEdgeDraft.BreakLinePair> createdPair in created
                            .Where(item => ReferenceEquals(item.Item1, state.Item1)))
                        {
                            SolidEdgeDraft.BreakLinePair pair = createdPair.Item2;
                            if (pair == null)
                            {
                                cleanupSucceeded = false;
                                log($"{Path.GetFileName(modelPath)} -> VISSZAÁLLÍTÁSI HIBA: a nézettörés objektumlistája null elemet tartalmaz.");
                                continue;
                            }
                            try { pair.Delete(); }
                            catch (Exception cleanupException)
                            {
                                cleanupSucceeded = false;
                                log(FormatProcessingError(modelPath, $"{state.Item2} töréspár-objektum eltávolítása", cleanupException));
                            }
                        }
                        for (int itemIndex = collection.Count; itemIndex > state.Item3; itemIndex--)
                        {
                            SolidEdgeDraft.BreakLinePair partial = collection.Item(itemIndex);
                            if (partial != null) partial.Delete();
                        }
                        state.Item1.DisplayBreakLinesInBrokenState = state.Item4;
                        state.Item1.Update();
                        if (collection.Count != state.Item3)
                            throw new InvalidOperationException($"A töréspár-gyűjtemény darabszáma nem állt vissza ({state.Item3} helyett {collection.Count}).");
                    }
                    catch (Exception cleanupException)
                    {
                        cleanupSucceeded = false;
                        log(FormatProcessingError(modelPath, $"{state.Item2} részleges töréseinek visszaállítása", cleanupException));
                    }
                }
                warning = true;
                log(FormatProcessingError(modelPath, "Natív Solid Edge nézettörés létrehozása", ex));
                rollbackComplete = cleanupSucceeded;
                return false;
            }
        }

        private static double[] GetStationPoint(SectionGeometryResult sectionGeometry, double station)
        {
            double distance = station - sectionGeometry.MinStation;
            double[] start = sectionGeometry.LongitudinalStartPoint;
            double[] axis = sectionGeometry.LongitudinalAxis;
            if (start == null || axis == null) throw new InvalidOperationException("A modellállomás nézetkoordinátára váltásához hiányzik a modell-tengelyreferencia.");
            return new[] { start[0] + axis[0] * distance, start[1] + axis[1] * distance, start[2] + axis[2] * distance };
        }

        private bool RestoreUnbrokenSectionViews(SolidEdgeDraft.DrawingView mainView, SolidEdgeDraft.DrawingView sideView,
            SolidEdgeDraft.DrawingView topView, double fallbackScale, double mainX, double mainY,
            SectionGeometryResult sectionGeometry, SolidEdgeDraft.Sheet sheet, string modelPath)
        {
            try
            {
                mainView.ScaleFactor = fallbackScale;
                sideView.ScaleFactor = fallbackScale;
                if (topView != null) topView.ScaleFactor = fallbackScale;
                mainView.SetOrigin(mainX, mainY);
                mainView.Update();
                sideView.Update();
                if (topView != null) topView.Update();

                mainView.Range(out _, out _, out double mainMaxX, out double mainMaxY);
                double sectionWidth = sectionGeometry.WidthMm / 1000.0 * fallbackScale;
                sideView.GetOrigin(out _, out double sideY);
                sideView.SetOrigin(mainMaxX + 0.008 + sectionWidth / 2.0, sideY);
                sideView.Update();
                if (topView != null)
                {
                    double topY = mainMaxY + 0.008 + sectionWidth / 2.0;
                    topView.SetOrigin(mainX, topY);
                    topView.Update();
                }

                var views = new List<SolidEdgeDraft.DrawingView> { mainView, sideView };
                if (topView != null) views.Add(topView);
                double sheetWidth = sheet.SheetSetup.SheetWidth;
                double sheetHeight = sheet.SheetSetup.SheetHeight;
                foreach (SolidEdgeDraft.DrawingView view in views)
                {
                    view.Range(out double minX, out double minY, out double maxX, out double maxY);
                    if (minX < 0.0 || minY < 0.0 || maxX > sheetWidth || maxY > sheetHeight)
                        throw new InvalidOperationException($"A visszaállított nézet kilóg a rajzlapról: X={minX:0.######}..{maxX:0.######}, Y={minY:0.######}..{maxY:0.######} m; lap={sheetWidth:0.######}×{sheetHeight:0.######} m.");
                    if (view.IsBroken) throw new InvalidOperationException("A nézet a visszaállítás után is törött állapotban maradt.");
                }
                log($"{Path.GetFileName(modelPath)} -> A töretlen visszaállítás ellenőrizve; lépték={ScaleToString(fallbackScale)}, a nézetek a rajzlapon belül vannak.");
                return true;
            }
            catch (Exception ex)
            {
                log(FormatProcessingError(modelPath, "Töretlen szelvénynézet visszaállítása és lapellenőrzése", ex));
                return false;
            }
        }

        private bool IsStationDirectionReversed(SolidEdgeDraft.DrawingView view, SectionGeometryResult sectionGeometry)
        {
            double[] first = sectionGeometry.LongitudinalStartPoint;
            double[] last = sectionGeometry.LongitudinalEndPoint;
            if (first == null || last == null) throw new InvalidOperationException("A szelvény tengelyirányú referencia-koordinátái hiányoznak.");
            view.ModelToView(first[0], first[1], first[2], out double firstViewX, out double firstViewY);
            view.ModelToView(last[0], last[1], last[2], out double lastViewX, out double lastViewY);
            view.ViewToSheet(firstViewX, firstViewY, out double firstSheetX, out _);
            view.ViewToSheet(lastViewX, lastViewY, out double lastSheetX, out _);
            if (Math.Abs(lastSheetX - firstSheetX) <= 1e-8)
                throw new InvalidOperationException("A szelvénytengely vízszintes vetülete nem határozható meg.");
            return lastSheetX < firstSheetX;
        }

        private void CenterSectionViews(SolidEdgeDraft.DrawingView mainView, SolidEdgeDraft.DrawingView sideView,
            SolidEdgeDraft.DrawingView topView, double availableWidth, string modelPath, ref bool warning)
        {
            try
            {
                mainView.Range(out double minX, out _, out double maxX, out _);
                sideView.Range(out double sideMinX, out _, out double sideMaxX, out _);
                minX = Math.Min(minX, sideMinX);
                maxX = Math.Max(maxX, sideMaxX);
                if (topView != null)
                {
                    topView.Range(out double topMinX, out _, out double topMaxX, out _);
                    minX = Math.Min(minX, topMinX);
                    maxX = Math.Max(maxX, topMaxX);
                }

                double targetCenter = availableWidth / 2.0;
                double shift = targetCenter - (minX + maxX) / 2.0;
                mainView.GetOrigin(out double mainOriginX, out double mainOriginY);
                sideView.GetOrigin(out double sideOriginX, out double sideOriginY);
                mainView.SetOrigin(mainOriginX + shift, mainOriginY);
                sideView.SetOrigin(sideOriginX + shift, sideOriginY);
                if (topView != null)
                {
                    topView.GetOrigin(out double topOriginX, out double topOriginY);
                    topView.SetOrigin(topOriginX + shift, topOriginY);
                }
                mainView.Update();
                sideView.Update();
                if (topView != null) topView.Update();
                log($"{Path.GetFileName(modelPath)} -> A szelvénynézet-csoport középre igazítva ({shift * 1000.0:0.##} mm). ");
            }
            catch (Exception ex)
            {
                warning = true;
                log(FormatProcessingError(modelPath, "Szelvénynézet-csoport középre igazítása", ex));
            }
        }

        private void DimensionViewComplete(SolidEdgeDraft.Sheet sheet, SolidEdgeDraft.DrawingView view, WorkMode mode,
            bool isTopFlangeView, string modelPath, ref bool warning)
        {
            try
            {
                SolidEdgeDraft.DVLines2d lines = view.DVLines2d;
                if (lines == null || lines.Count == 0) return;

                double scale = view.ScaleFactor;
                double tol = Math.Max(0.0008 * scale, 1e-5);

                double minX = double.MaxValue, maxX = double.MinValue;
                double minY = double.MaxValue, maxY = double.MinValue;

                object horizAxisRef = null;
                double maxHorizLen = -1;
                object vertAxisRef = null;
                double maxVertLen = -1;

                var allEndpoints = new List<DimAnchor>();
                var slopedEndpoints = new List<DimAnchor>();

                for (int i = 1; i <= lines.Count; i++)
                {
                    try
                    {
                        SolidEdgeDraft.DVLine2d line = lines.Item(i);
                        line.GetStartPoint(out double vx1, out double vy1);
                        line.GetEndPoint(out double vx2, out double vy2);

                        view.ViewToSheet(vx1, vy1, out double sx1, out double sy1);
                        view.ViewToSheet(vx2, vy2, out double sx2, out double sy2);

                        double dx = Math.Abs(sx2 - sx1);
                        double dy = Math.Abs(sy2 - sy1);
                        double len = Math.Sqrt(dx * dx + dy * dy);
                        if (len < 1e-5) continue;

                        object lRef = line.Reference;

                        if (sx1 < minX) minX = sx1; if (sx2 < minX) minX = sx2;
                        if (sx1 > maxX) maxX = sx1; if (sx2 > maxX) maxX = sx2;
                        if (sy1 < minY) minY = sy1; if (sy2 < minY) minY = sy2;
                        if (sy1 > maxY) maxY = sy1; if (sy2 > maxY) maxY = sy2;

                        if (dy <= 1e-4 && dx > maxHorizLen)
                        {
                            maxHorizLen = dx;
                            horizAxisRef = lRef;
                        }
                        if (dx <= 1e-4 && dy > maxVertLen)
                        {
                            maxVertLen = dy;
                            vertAxisRef = lRef;
                        }

                        var a1 = new DimAnchor { Reference = lRef, X = sx1, Y = sy1 };
                        var a2 = new DimAnchor { Reference = lRef, X = sx2, Y = sy2 };
                        allEndpoints.Add(a1);
                        allEndpoints.Add(a2);

                        if (dx > tol && dy > tol)
                        {
                            slopedEndpoints.Add(a1);
                            slopedEndpoints.Add(a2);
                        }
                    }
                    catch { }
                }

                if (allEndpoints.Count < 2 || (maxX - minX) < 1e-4 || (maxY - minY) < 1e-4) return;

                DimAnchor leftBottom = allEndpoints.Where(a => Math.Abs(a.X - minX) <= tol).OrderBy(a => a.Y).First();
                DimAnchor rightBottom = allEndpoints.Where(a => Math.Abs(a.X - maxX) <= tol).OrderBy(a => a.Y).First();
                DimAnchor leftTop = allEndpoints.Where(a => Math.Abs(a.X - minX) <= tol).OrderByDescending(a => a.Y).First();
                DimAnchor rightTop = allEndpoints.Where(a => Math.Abs(a.X - maxX) <= tol).OrderByDescending(a => a.Y).First();

                DimAnchor bottomLeft = allEndpoints.Where(a => Math.Abs(a.Y - minY) <= tol).OrderBy(a => a.X).First();
                DimAnchor topLeft = allEndpoints.Where(a => Math.Abs(a.Y - maxY) <= tol).OrderBy(a => a.X).First();
                DimAnchor bottomRight = allEndpoints.Where(a => Math.Abs(a.Y - minY) <= tol).OrderByDescending(a => a.X).First();
                DimAnchor topRight = allEndpoints.Where(a => Math.Abs(a.Y - maxY) <= tol).OrderByDescending(a => a.X).First();

                dynamic dims = ((dynamic)sheet).Dimensions;
                dims.AxisMode = 1;

                int bottomRow = 1;
                int topRow = 1;
                int leftRow = 1;
                int rightRow = 1;

                var holeAnchors = new List<DimAnchor>();
                try
                {
                    SolidEdgeDraft.DVCircles2d circles = view.DVCircles2d;
                    if (circles != null && circles.Count > 0)
                    {
                        var labeledDiameters = new HashSet<int>();

                        for (int i = 1; i <= circles.Count; i++)
                        {
                            try
                            {
                                SolidEdgeDraft.DVCircle2d c = circles.Item(i);
                                c.GetCenterPoint(out double vcx, out double vcy);
                                view.ViewToSheet(vcx, vcy, out double scx, out double scy);

                                object cRef = c.Reference;
                                holeAnchors.Add(new DimAnchor { Reference = cRef, X = scx, Y = scy });

                                int diaKey = (int)Math.Round(c.Diameter * 10000.0);
                                if (!labeledDiameters.Contains(diaKey))
                                {
                                    labeledDiameters.Add(diaKey);
                                    PlaceDiameterDimension(dims, cRef, scx, scy);
                                }
                            }
                            catch { }
                        }
                    }
                }
                catch { }

                if (holeAnchors.Count > 0)
                {
                    var uniqueHoleX = DeduplicateByCoord(
                        holeAnchors.Where(h => h.X > minX + tol && h.X < maxX - tol).OrderBy(h => h.Y),
                        h => h.X, tol);

                    if (uniqueHoleX.Count > 0)
                    {
                        var hChain = new List<DimAnchor> { leftBottom };
                        hChain.AddRange(uniqueHoleX);
                        hChain.Add(rightBottom);

                        if (PlaceHorizontalChain(dims, hChain, minY, maxY, true, bottomRow, horizAxisRef, tol))
                            bottomRow++;
                    }

                    var uniqueHoleY = DeduplicateByCoord(
                        holeAnchors.Where(h => h.Y > minY + tol && h.Y < maxY - tol)
                                   .OrderByDescending(h => isTopFlangeView ? h.X : -h.X),
                        h => h.Y, tol);

                    if (uniqueHoleY.Count > 0)
                    {
                        if (isTopFlangeView)
                        {
                            var vChain = new List<DimAnchor> { bottomRight };
                            vChain.AddRange(uniqueHoleY);
                            vChain.Add(topRight);
                            if (PlaceVerticalChain(dims, vChain, minX, maxX, false, rightRow, vertAxisRef, tol))
                                rightRow++;
                        }
                        else
                        {
                            bool coveredByChamfer = uniqueHoleY.All(uh => slopedEndpoints.Any(se => Math.Abs(se.Y - uh.Y) <= tol));
                            if (!coveredByChamfer)
                            {
                                var vChain = new List<DimAnchor> { bottomLeft };
                                vChain.AddRange(uniqueHoleY);
                                vChain.Add(topLeft);
                                if (PlaceVerticalChain(dims, vChain, minX, maxX, true, leftRow, vertAxisRef, tol))
                                    leftRow++;
                            }
                        }
                    }
                }

                if (slopedEndpoints.Count > 0)
                {
                    if (mode == WorkMode.Lemez)
                    {
                        double midX = 0.5 * (minX + maxX);
                        double midY = 0.5 * (minY + maxY);

                        var topBreaks = DeduplicateByCoord(
                            slopedEndpoints.Where(p => p.X > minX + tol && p.X < maxX - tol && p.Y >= midY).OrderByDescending(p => p.Y),
                            p => p.X, tol);
                        if (topBreaks.Count > 0)
                        {
                            var chain = new List<DimAnchor> { leftTop };
                            chain.AddRange(topBreaks);
                            chain.Add(rightTop);
                            if (PlaceHorizontalChain(dims, chain, minY, maxY, false, topRow, horizAxisRef, tol))
                                topRow++;
                        }

                        var botBreaks = DeduplicateByCoord(
                            slopedEndpoints.Where(p => p.X > minX + tol && p.X < maxX - tol && p.Y <= midY).OrderBy(p => p.Y),
                            p => p.X, tol);
                        if (botBreaks.Count > 0)
                        {
                            var chain = new List<DimAnchor> { leftBottom };
                            chain.AddRange(botBreaks);
                            chain.Add(rightBottom);
                            if (PlaceHorizontalChain(dims, chain, minY, maxY, true, bottomRow, horizAxisRef, tol))
                                bottomRow++;
                        }

                        var leftBreaks = DeduplicateByCoord(
                            slopedEndpoints.Where(p => p.Y > minY + tol && p.Y < maxY - tol && p.X <= midX).OrderBy(p => p.X),
                            p => p.Y, tol);
                        if (leftBreaks.Count > 0)
                        {
                            var chain = new List<DimAnchor> { bottomLeft };
                            chain.AddRange(leftBreaks);
                            chain.Add(topLeft);
                            if (PlaceVerticalChain(dims, chain, minX, maxX, true, leftRow, vertAxisRef, tol))
                                leftRow++;
                        }

                        var rightBreaks = DeduplicateByCoord(
                            slopedEndpoints.Where(p => p.Y > minY + tol && p.Y < maxY - tol && p.X > midX).OrderByDescending(p => p.X),
                            p => p.Y, tol);
                        if (rightBreaks.Count > 0)
                        {
                            var chain = new List<DimAnchor> { bottomRight };
                            chain.AddRange(rightBreaks);
                            chain.Add(topRight);
                            if (PlaceVerticalChain(dims, chain, minX, maxX, false, rightRow, vertAxisRef, tol))
                                rightRow++;
                        }
                    }
                    else if (mode == WorkMode.Elem && !isTopFlangeView)
                    {
                        var elemBreaks = DeduplicateByCoord(
                            slopedEndpoints.Where(p => p.X > minX + tol && p.X < maxX - tol).OrderBy(p => p.Y),
                            p => p.X, tol);
                        if (elemBreaks.Count > 0)
                        {
                            var chain = new List<DimAnchor> { leftBottom };
                            chain.AddRange(elemBreaks);
                            chain.Add(rightBottom);
                            if (PlaceHorizontalChain(dims, chain, minY, maxY, true, bottomRow, horizAxisRef, tol))
                                bottomRow++;
                        }
                    }
                }

                if (!isTopFlangeView)
                {
                    PlaceHorizontalChain(dims, new List<DimAnchor> { leftBottom, rightBottom }, minY, maxY, true, bottomRow, horizAxisRef, tol);
                    PlaceVerticalChain(dims, new List<DimAnchor> { bottomLeft, topLeft }, minX, maxX, true, leftRow, vertAxisRef, tol);
                }
            }
            catch (Exception ex)
            {
                warning = true;
                log(FormatProcessingError(modelPath, nameof(DimensionViewComplete), ex));
            }
        }

        private List<DimAnchor> DeduplicateByCoord(IEnumerable<DimAnchor> items, Func<DimAnchor, double> selector, double tol)
        {
            var sorted = items.OrderBy(selector).ToList();
            var result = new List<DimAnchor>();

            foreach (var item in sorted)
            {
                double val = selector(item);
                if (result.Count == 0 || Math.Abs(val - selector(result.Last())) > tol)
                {
                    result.Add(item);
                }
            }
            return result;
        }

        private void PlaceDiameterDimension(dynamic dims, object circleRef, double scx, double scy)
        {
            double lblX = scx + 0.010;
            double lblY = scy + 0.010;
            try
            {
                dims.AddRadialDiameter(circleRef, lblX, lblY, 0.0, true);
            }
            catch
            {
                try { dims.AddRadialDiameter(circleRef, lblX, lblY, 0.0); }
                catch
                {
                    try { dims.AddDiameter(circleRef, lblX, lblY, 0.0, true); } catch { }
                }
            }
        }

        private bool EnsureFoldedViewOutside(SolidEdgeDraft.DrawingView anchor, SolidEdgeDraft.DrawingView folded,
            double originX, double originY, bool horizontal, string modelPath, string viewType, ref bool warning)
        {
            try
            {
                anchor.Range(out double anchorMinX, out double anchorMinY, out double anchorMaxX, out double anchorMaxY);
                folded.Range(out double foldedMinX, out double foldedMinY, out double foldedMaxX, out double foldedMaxY);
                double gap = 0.008;
                double move = horizontal ? anchorMaxX + gap - foldedMinX : anchorMaxY + gap - foldedMinY;
                if (move > 0.00005)
                {
                    folded.SetOrigin(horizontal ? originX + move : originX, horizontal ? originY : originY + move);
                    folded.Update();
                    folded.Range(out foldedMinX, out foldedMinY, out foldedMaxX, out foldedMaxY);
                }

                bool separate = horizontal ? foldedMinX >= anchorMaxX + gap - 0.00005
                    : foldedMinY >= anchorMaxY + gap - 0.00005;
                if (!separate)
                {
                    warning = true;
                    log(FormatProcessingError(modelPath, "Nézetek tényleges tartományának ellenőrzése / " + viewType,
                        new InvalidOperationException("A nézet a korrigált elhelyezés után is átfed a hossznézettel.")));
                }
                return separate;
            }
            catch (Exception ex)
            {
                warning = true;
                log(FormatProcessingError(modelPath, "Nézetek tényleges tartományának ellenőrzése / " + viewType, ex));
                return false;
            }
        }

        private void UpdateDimensionView(SolidEdgeDraft.DrawingView view, WorkMode mode, string modelPath,
            string operation, ref bool warning)
        {
            try { view.Update(); }
            catch (Exception ex)
            {
                if (mode == WorkMode.Elem)
                {
                    warning = true;
                    log(FormatProcessingError(modelPath, operation, ex));
                }
            }
        }

        private void EnsureLongAxisIsHorizontal(SolidEdgeDraft.DrawingView view, SectionGeometryResult section,
            double modelLengthMm, double scale, string modelPath, ref bool warning)
        {
            try
            {
                double expectedLength = modelLengthMm / 1000.0 * scale;
                view.Range(out double minX, out double minY, out double maxX, out double maxY);
                double width = maxX - minX;
                double height = maxY - minY;
                double tolerance = Math.Max(0.001, Math.Max(width, height) * 0.10);
                if (height > width && Math.Abs(height - expectedLength) <= tolerance)
                {
                    dynamic dynamicView = view;
                    dynamicView.RotationAngle = Convert.ToDouble(dynamicView.RotationAngle) + Math.PI / 2.0;
                    view.Update();
                    section.RotationDegrees = (section.RotationDegrees + 90) % 360;
                    view.Range(out minX, out minY, out maxX, out maxY);
                    width = maxX - minX;
                    height = maxY - minY;
                    log($"{Path.GetFileName(modelPath)} -> Korrekció: a teljes nézetrendszer 90°-kal elforgatva; végleges forgatás={section.RotationDegrees}°, hossznézet={width * 1000.0:0.##}×{height * 1000.0:0.##} mm.");
                }

                if (Math.Abs(width - expectedLength) > Math.Max(0.001, expectedLength * 0.10))
                {
                    warning = true;
                    log(FormatProcessingError(modelPath, "Hossznézet vetületi méretellenőrzése",
                        new InvalidOperationException($"A főnézet vízszintes kiterjedése {width * 1000.0:0.##} mm, a várt vetített hossz {expectedLength * 1000.0:0.##} mm.")));
                }
            }
            catch (Exception ex)
            {
                warning = true;
                log(FormatProcessingError(modelPath, "Hossznézet vízszintes tájolásának ellenőrzése", ex));
            }
        }

        private void EnsureSectionViewRoles(ref SolidEdgeDraft.DrawingView mainView,
            ref SolidEdgeDraft.DrawingView sectionView, SectionGeometryResult section,
            double modelLengthMm, double scale, double mainX, double mainY, string modelPath, ref bool warning)
        {
            if (section == null) return;
            try
            {
                double expectedLength = modelLengthMm / 1000.0 * scale;
                mainView.Range(out double mainMinX, out double mainMinY, out double mainMaxX, out double mainMaxY);
                sectionView.Range(out double sectionMinX, out double sectionMinY, out double sectionMaxX, out double sectionMaxY);
                double mainSpan = Math.Max(mainMaxX - mainMinX, mainMaxY - mainMinY);
                double sectionSpan = Math.Max(sectionMaxX - sectionMinX, sectionMaxY - sectionMinY);
                int longitudinalView = SectionGeometryAnalysis.SelectLongitudinalViewIndex(mainSpan, sectionSpan, expectedLength);

                if (longitudinalView == 1)
                {
                    SolidEdgeDraft.DrawingView previousMain = mainView;
                    mainView = sectionView;
                    sectionView = previousMain;
                    mainView.SetOrigin(mainX, mainY);
                    mainView.Update();
                    mainView.Range(out _, out _, out mainMaxX, out mainMaxY);
                    double desiredSectionWidth = section.WidthMm / 1000.0 * scale;
                    double targetSectionX = mainMaxX + 0.008 + desiredSectionWidth / 2.0;
                    sectionView.SetOrigin(targetSectionX, mainY);
                    sectionView.Update();
                    log($"{Path.GetFileName(modelPath)} -> Korrekció: a vetületi kiterjedés alapján a hossz- és keresztmetszeti nézet szerepe felcserélve; hossznézet balra, keresztmetszet jobbra.");
                }
                else if (longitudinalView < 0)
                {
                    warning = true;
                    log(FormatProcessingError(modelPath, "Hossz- és keresztmetszeti nézet azonosítása",
                        new InvalidOperationException($"A modelhosszhoz egyik nézet sem illeszkedik. Főnézet: {mainSpan * 1000.0:0.##} mm, oldalnézet: {sectionSpan * 1000.0:0.##} mm, várt: {expectedLength * 1000.0:0.##} mm.")));
                }
            }
            catch (Exception ex)
            {
                warning = true;
                log(FormatProcessingError(modelPath, "Vetületi nézetszerepek és modelltengely ellenőrzése", ex));
            }
        }

        private void LogSectionViewMetrics(SolidEdgeDraft.DrawingView mainView, SolidEdgeDraft.DrawingView sectionView,
            SectionGeometryResult section, double scale, string modelPath, ref bool warning)
        {
            if (section == null) return;
            try
            {
                mainView.Range(out double mainMinX, out double mainMinY, out double mainMaxX, out double mainMaxY);
                sectionView.Range(out double sectionMinX, out double sectionMinY, out double sectionMaxX, out double sectionMaxY);
                if (!TryGetProjectedEdgeBounds(sectionView, out double edgeMinX, out double edgeMinY,
                    out double edgeMaxX, out double edgeMaxY))
                    throw new InvalidOperationException("A keresztmetszeti nézetből nem olvasható ki vetületi modellél-tartomány.");

                double sectionWidth = (edgeMaxX - edgeMinX) * 1000.0;
                double sectionHeight = (edgeMaxY - edgeMinY) * 1000.0;
                double expectedWidth = section.WidthMm * scale;
                double expectedHeight = section.HeightMm * scale;
                double tolerance = Math.Max(0.5, Math.Max(expectedWidth, expectedHeight) * 0.10);
                bool widthCorrect = Math.Abs(sectionWidth - expectedWidth) <= tolerance;
                bool heightCorrect = Math.Abs(sectionHeight - expectedHeight) <= tolerance;
                log($"{Path.GetFileName(modelPath)} -> Vetületi szerepek: hossznézet=bal, keresztmetszet=jobb; hossznézet {((mainMaxX-mainMinX)*1000.0):0.##}×{((mainMaxY-mainMinY)*1000.0):0.##} mm; keresztmetszet modellélekből {sectionWidth:0.##}×{sectionHeight:0.##} mm, nézettartományból {((sectionMaxX-sectionMinX)*1000.0):0.##}×{((sectionMaxY-sectionMinY)*1000.0):0.##} mm, várt {expectedWidth:0.##}×{expectedHeight:0.##} mm; gerinc függőleges={heightCorrect}.");
                if (!widthCorrect || !heightCorrect)
                {
                    warning = true;
                    log(FormatProcessingError(modelPath, "Keresztmetszeti vetület szélesség/magasság ellenőrzése",
                        new InvalidOperationException("A tényleges vetületi befoglaló méret nem egyezik az elemzett álló keresztmetszettel.")));
                }
            }
            catch (Exception ex)
            {
                warning = true;
                log(FormatProcessingError(modelPath, "Vetületi nézetek méret- és gerincirány-diagnosztikája", ex));
            }
        }

        private static bool TryGetProjectedEdgeBounds(SolidEdgeDraft.DrawingView view,
            out double minX, out double minY, out double maxX, out double maxY)
        {
            minX = double.PositiveInfinity;
            minY = double.PositiveInfinity;
            maxX = double.NegativeInfinity;
            maxY = double.NegativeInfinity;

            SolidEdgeDraft.DVLines2d lines = view.DVLines2d;
            if (lines != null)
            {
                for (int i = 1; i <= lines.Count; i++)
                {
                    SolidEdgeDraft.DVLine2d line = lines.Item(i);
                    if (line.EdgeType != SolidEdgeDraft.GraphicMemberEdgeTypeConstants.seModelEdgeType &&
                        line.EdgeType != SolidEdgeDraft.GraphicMemberEdgeTypeConstants.seSilhouetteEdgeType)
                        continue;
                    if (line.ShowHideEdgeOverride[System.Reflection.Missing.Value] ==
                        SolidEdgeDraft.DVShowHideEdgeOverrideType.DVShowHideEdgeOverrideHide)
                        continue;

                    line.GetStartPoint(out double x1, out double y1);
                    line.GetEndPoint(out double x2, out double y2);
                    view.ViewToSheet(x1, y1, out double sx1, out double sy1);
                    view.ViewToSheet(x2, y2, out double sx2, out double sy2);
                    IncludeProjectedPoint(sx1, sy1, ref minX, ref minY, ref maxX, ref maxY);
                    IncludeProjectedPoint(sx2, sy2, ref minX, ref minY, ref maxX, ref maxY);
                }
            }

            SolidEdgeDraft.DVCircles2d circles = view.DVCircles2d;
            if (circles != null)
            {
                for (int i = 1; i <= circles.Count; i++)
                {
                    SolidEdgeDraft.DVCircle2d circle = circles.Item(i);
                    if (circle.EdgeType != SolidEdgeDraft.GraphicMemberEdgeTypeConstants.seModelEdgeType &&
                        circle.EdgeType != SolidEdgeDraft.GraphicMemberEdgeTypeConstants.seSilhouetteEdgeType)
                        continue;
                    circle.GetCenterPoint(out double x, out double y);
                    double radius = circle.Diameter / 2.0;
                    IncludeProjectedViewPoint(view, x - radius, y, ref minX, ref minY, ref maxX, ref maxY);
                    IncludeProjectedViewPoint(view, x + radius, y, ref minX, ref minY, ref maxX, ref maxY);
                    IncludeProjectedViewPoint(view, x, y - radius, ref minX, ref minY, ref maxX, ref maxY);
                    IncludeProjectedViewPoint(view, x, y + radius, ref minX, ref minY, ref maxX, ref maxY);
                }
            }

            return !double.IsInfinity(minX) && !double.IsInfinity(minY) &&
                !double.IsInfinity(maxX) && !double.IsInfinity(maxY);
        }

        private static void IncludeProjectedViewPoint(SolidEdgeDraft.DrawingView view, double x, double y,
            ref double minX, ref double minY, ref double maxX, ref double maxY)
        {
            view.ViewToSheet(x, y, out double sheetX, out double sheetY);
            IncludeProjectedPoint(sheetX, sheetY, ref minX, ref minY, ref maxX, ref maxY);
        }

        private static void IncludeProjectedPoint(double x, double y,
            ref double minX, ref double minY, ref double maxX, ref double maxY)
        {
            minX = Math.Min(minX, x);
            minY = Math.Min(minY, y);
            maxX = Math.Max(maxX, x);
            maxY = Math.Max(maxY, y);
        }

        private bool PlaceHorizontalChain(dynamic dims, List<DimAnchor> chain, double viewMinY, double viewMaxY, bool isBottom, int row, object horizAxisRef, double tol)
        {
            if (chain == null || chain.Count < 2) return false;
            bool anyPlaced = false;
            double rowOffset = 0.008 * row;

            for (int i = 0; i < chain.Count - 1; i++)
            {
                DimAnchor a1 = chain[i];
                DimAnchor a2 = chain[i + 1];
                double dx = Math.Abs(a2.X - a1.X);
                if (dx <= tol) continue;

                try
                {
                    // Szigorúan VÍZSZINTES vetületi méret létrehozása kényszerítve
                    dynamic dim = dims.AddHorizontalDistance(a1.Reference, a1.X, a1.Y, 0.0, true, a2.Reference, a2.X, a2.Y, 0.0, true);

                    double baseY = Math.Min(a1.Y, a2.Y);
                    double td = isBottom
                        ? -(baseY - viewMinY) - rowOffset
                        : (viewMaxY - baseY) + rowOffset;

                    dim.TrackDistance = td;

                    double dummy1 = 0, dummy2 = 0;
                    try
                    {
                        dim.Range(out dummy1, out double dminY, out dummy2, out double dmaxY);
                        if (isBottom && dminY > viewMinY) dim.TrackDistance = -td;
                        else if (!isBottom && dmaxY < viewMaxY) dim.TrackDistance = -td;
                    }
                    catch { }

                    anyPlaced = true;
                }
                catch { }
            }
            return anyPlaced;
        }

        private bool PlaceVerticalChain(dynamic dims, List<DimAnchor> chain, double viewMinX, double viewMaxX, bool isLeft, int row, object vertAxisRef, double tol)
        {
            if (chain == null || chain.Count < 2) return false;
            bool anyPlaced = false;
            double rowOffset = 0.008 * row;

            for (int i = 0; i < chain.Count - 1; i++)
            {
                DimAnchor a1 = chain[i];
                DimAnchor a2 = chain[i + 1];
                double dy = Math.Abs(a2.Y - a1.Y);
                if (dy <= tol) continue;

                try
                {
                    // Szigorúan FÜGGŐLEGES vetületi méret létrehozása kényszerítve
                    dynamic dim = dims.AddVerticalDistance(a1.Reference, a1.X, a1.Y, 0.0, true, a2.Reference, a2.X, a2.Y, 0.0, true);

                    double baseX = Math.Max(a1.X, a2.X);
                    double td = isLeft
                        ? -((baseX - viewMinX) + rowOffset)
                        : (viewMaxX - baseX) + rowOffset;

                    dim.TrackDistance = td;

                    double dummy1 = 0, dummy2 = 0;
                    try
                    {
                        dim.Range(out double dminX, out dummy1, out double dmaxX, out dummy2);
                        if (isLeft && dminX > viewMinX) dim.TrackDistance = -td;
                        else if (!isLeft && dmaxX < viewMaxX) dim.TrackDistance = -td;
                    }
                    catch { }

                    anyPlaced = true;
                }
                catch { }
            }
            return anyPlaced;
        }

        private void AddOverallDimensions(SolidEdgeDraft.Sheet sheet, SolidEdgeDraft.DrawingView view, bool addHorizontal,
            bool addVertical, string modelPath, ref bool warning)
        {
            try
            {
                SolidEdgeDraft.DVLines2d lines = view.DVLines2d;
                if (lines == null || lines.Count == 0) return;

                SolidEdgeDraft.DVLine2d minXLine = null, maxXLine = null, minYLine = null, maxYLine = null;
                double minX = double.MaxValue, maxX = double.MinValue;
                double minY = double.MaxValue, maxY = double.MinValue;
                double minX_Y = 0, maxX_Y = 0, minY_X = 0, maxY_X = 0;

                for (int i = 1; i <= lines.Count; i++)
                {
                    SolidEdgeDraft.DVLine2d line = lines.Item(i);
                    line.GetStartPoint(out double x1, out double y1);
                    line.GetEndPoint(out double x2, out double y2);

                    view.ViewToSheet(x1, y1, out double sx1, out double sy1);
                    view.ViewToSheet(x2, y2, out double sx2, out double sy2);

                    if (sx1 < minX) { minX = sx1; minX_Y = sy1; minXLine = line; }
                    if (sx2 < minX) { minX = sx2; minX_Y = sy2; minXLine = line; }
                    if (sx1 > maxX) { maxX = sx1; maxX_Y = sy1; maxXLine = line; }
                    if (sx2 > maxX) { maxX = sx2; maxX_Y = sy2; maxXLine = line; }
                    if (sy1 < minY) { minY = sy1; minY_X = sx1; minYLine = line; }
                    if (sy2 < minY) { minY = sy2; minY_X = sx2; minYLine = line; }
                    if (sy1 > maxY) { maxY = sy1; maxY_X = sx1; maxYLine = line; }
                    if (sy2 > maxY) { maxY = sy2; maxY_X = sx2; maxYLine = line; }
                }

                dynamic dims = ((dynamic)sheet).Dimensions;
                dims.AxisMode = 1;

                if (addHorizontal && minXLine != null && maxXLine != null && (maxX - minX) > 0.0001)
                {
                    object ref1 = minXLine.Reference;
                    object ref2 = maxXLine.Reference;
                    dynamic dimH = dims.AddDistanceBetweenObjects(ref1, minX, minX_Y, 0.0, true, ref2, maxX, maxX_Y, 0.0, true);
                    dimH.TrackDistance = -(Math.Min(minX_Y, maxX_Y) - minY) - 0.008;
                }

                if (addVertical && minYLine != null && maxYLine != null && (maxY - minY) > 0.0001)
                {
                    object ref1 = minYLine.Reference;
                    object ref2 = maxYLine.Reference;
                    dynamic dimV = dims.AddDistanceBetweenObjects(ref1, minY_X, minY, 0.0, true, ref2, maxY_X, maxY, 0.0, true);
                    dimV.TrackDistance = (maxX - Math.Max(minY_X, maxY_X)) + 0.008;
                }
            }
            catch (Exception ex)
            {
                warning = true;
                log(FormatProcessingError(modelPath, nameof(AddOverallDimensions), ex));
            }
        }
    }
}
