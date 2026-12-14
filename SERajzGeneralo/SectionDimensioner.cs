using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using SolidEdgeDraft;
using SolidEdgeFrameworkSupport;

namespace SERajzGeneralo
{
    internal static class SectionDimensioner
    {
        private const double GeometryTolerance = 0.00002;
        private const double PositionTolerance = 0.00005;

        private sealed class LinePoint
        {
            internal object Reference;
            internal DVLine2d Axis;
            internal double X;
            internal double Y;
        }

        private sealed class LineGeometry
        {
            internal object Reference;
            internal DVLine2d Axis;
            internal double X1;
            internal double Y1;
            internal double X2;
            internal double Y2;
            internal double MinX { get { return Math.Min(X1, X2); } }
            internal double MaxX { get { return Math.Max(X1, X2); } }
            internal double MinY { get { return Math.Min(Y1, Y2); } }
            internal double MaxY { get { return Math.Max(Y1, Y2); } }
            internal double Width { get { return MaxX - MinX; } }
            internal double Height { get { return MaxY - MinY; } }
        }

        private sealed class HolePoint
        {
            internal object Reference;
            internal double X;
            internal double Y;
            internal double Diameter;
        }

        public static void Apply(Sheet sheet, DrawingView mainView, DrawingView sectionView,
            DrawingView topView, string modelPath, Action<string> log, ref bool warning)
        {
            var labeledDiameters = new HashSet<int>();
            DimensionView(sheet, mainView, "hossznézet", true, true, labeledDiameters, modelPath, log, ref warning);
            if (topView != null)
                DimensionView(sheet, topView, "felülnézet", false, false, labeledDiameters, modelPath, log, ref warning);
            DimensionView(sheet, sectionView, "keresztmetszeti nézet", true, false,
                labeledDiameters, modelPath, log, ref warning);
        }

        private static void DimensionView(Sheet sheet, DrawingView view, string viewType,
            bool overallHorizontal, bool overallVertical, HashSet<int> labeledDiameters,
            string modelPath, Action<string> log, ref bool warning)
        {
            List<LineGeometry> lines = ReadLines(view, viewType, modelPath, log, ref warning);
            List<HolePoint> holes = ReadCircles(view, viewType, modelPath, log, ref warning);
            if (lines.Count == 0)
            {
                warning = true;
                log(Error(modelPath, viewType, "DVLines2d", new InvalidOperationException("Nem található látható, méretezhető modellkontúr.")));
                PlaceDiameterCallouts((Dimensions)sheet.Dimensions, holes, labeledDiameters, viewType, modelPath, log, ref warning);
                return;
            }

            double minX = lines.Min(line => line.MinX);
            double maxX = lines.Max(line => line.MaxX);
            double minY = lines.Min(line => line.MinY);
            double maxY = lines.Max(line => line.MaxY);
            if (maxX - minX <= GeometryTolerance || maxY - minY <= GeometryTolerance)
            {
                warning = true;
                log(Error(modelPath, viewType, "Kontúrhatárok", new InvalidOperationException("A nézet befoglaló tartománya nem alkalmas lineáris méretezésre.")));
                PlaceDiameterCallouts((Dimensions)sheet.Dimensions, holes, labeledDiameters, viewType, modelPath, log, ref warning);
                return;
            }

            LinePoint left = ExtremePoint(lines, horizontal: false, minimum: true);
            LinePoint right = ExtremePoint(lines, horizontal: false, minimum: false);
            LinePoint bottom = ExtremePoint(lines, horizontal: true, minimum: true);
            LinePoint top = ExtremePoint(lines, horizontal: true, minimum: false);
            DVLine2d horizontalAxis = lines.Where(line => line.Height <= GeometryTolerance && line.Width > GeometryTolerance)
                .OrderByDescending(line => line.Width).Select(line => line.Axis).FirstOrDefault();
            DVLine2d verticalAxis = lines.Where(line => line.Width <= GeometryTolerance && line.Height > GeometryTolerance)
                .OrderByDescending(line => line.Height).Select(line => line.Axis).FirstOrDefault();

            List<HolePoint> interior = holes.Where(hole => hole.X > minX + GeometryTolerance && hole.X < maxX - GeometryTolerance &&
                hole.Y > minY + GeometryTolerance && hole.Y < maxY - GeometryTolerance).ToList();
            var dimensions = (Dimensions)sheet.Dimensions;

            if (overallHorizontal)
            {
                PlaceLinear(dimensions, left, right, horizontalAxis, horizontal: true,
                    minY - (interior.Count > 0 ? PlateDimensionLayout.OutsideOffset : PlateDimensionLayout.InsideOffset),
                    viewType, "teljes vízszintes befoglaló méret", modelPath, log, ref warning);
            }
            if (overallVertical)
            {
                PlaceLinear(dimensions, bottom, top, verticalAxis, horizontal: false,
                    minX - (interior.Count > 0 ? PlateDimensionLayout.OutsideOffset : PlateDimensionLayout.InsideOffset),
                    viewType, "teljes függőleges befoglaló méret", modelPath, log, ref warning);
            }

            PlaceHoleChains(dimensions, interior, left, right, bottom, top, horizontalAxis, verticalAxis,
                minX, maxX, minY, maxY, viewType, modelPath, log, ref warning);
            PlaceDiameterCallouts(dimensions, holes, labeledDiameters, viewType, modelPath, log, ref warning);
        }

        private static List<LineGeometry> ReadLines(DrawingView view, string viewType, string modelPath,
            Action<string> log, ref bool warning)
        {
            var result = new List<LineGeometry>();
            try
            {
                DVLines2d source = view.DVLines2d;
                if (source == null) return result;
                for (int i = 1; i <= source.Count; i++)
                {
                    try
                    {
                        DVLine2d line = source.Item(i);
                        if (!IsDimensionableEdge(line.EdgeType) ||
                            line.ShowHideEdgeOverride[Missing.Value] == DVShowHideEdgeOverrideType.DVShowHideEdgeOverrideHide)
                            continue;
                        line.GetStartPoint(out double x1, out double y1);
                        line.GetEndPoint(out double x2, out double y2);
                        view.ViewToSheet(x1, y1, out double sx1, out double sy1);
                        view.ViewToSheet(x2, y2, out double sx2, out double sy2);
                        if (Math.Abs(sx2 - sx1) <= GeometryTolerance && Math.Abs(sy2 - sy1) <= GeometryTolerance)
                            continue;
                        object reference = line.Reference;
                        if (reference == null)
                            throw new InvalidOperationException("A modellél nem adott méretezhető COM-referenciát.");
                        result.Add(new LineGeometry { Reference = reference, Axis = line, X1 = sx1, Y1 = sy1, X2 = sx2, Y2 = sy2 });
                    }
                    catch (Exception ex)
                    {
                        warning = true;
                        log(Error(modelPath, viewType, "DVLines2d.Item(" + i + ") / él szűrése és ViewToSheet", ex));
                    }
                }
            }
            catch (Exception ex)
            {
                warning = true;
                log(Error(modelPath, viewType, "DVLines2d beolvasása", ex));
            }
            return result;
        }

        private static List<HolePoint> ReadCircles(DrawingView view, string viewType, string modelPath,
            Action<string> log, ref bool warning)
        {
            var result = new List<HolePoint>();
            try
            {
                DVCircles2d source = view.DVCircles2d;
                if (source == null) return result;
                for (int i = 1; i <= source.Count; i++)
                {
                    try
                    {
                        DVCircle2d circle = source.Item(i);
                        if (!IsDimensionableEdge(circle.EdgeType) || circle.Diameter <= GeometryTolerance)
                            continue;
                        circle.GetCenterPoint(out double x, out double y);
                        view.ViewToSheet(x, y, out double sheetX, out double sheetY);
                        object reference = circle.Reference;
                        if (reference == null)
                            throw new InvalidOperationException("A körél nem adott méretezhető COM-referenciát.");
                        result.Add(new HolePoint { Reference = reference, X = sheetX, Y = sheetY, Diameter = circle.Diameter });
                    }
                    catch (Exception ex)
                    {
                        warning = true;
                        log(Error(modelPath, viewType, "DVCircles2d.Item(" + i + ") / furat felismerése", ex));
                    }
                }
            }
            catch (Exception ex)
            {
                warning = true;
                log(Error(modelPath, viewType, "DVCircles2d beolvasása", ex));
            }
            return result;
        }

        private static bool IsDimensionableEdge(GraphicMemberEdgeTypeConstants edgeType)
        {
            return edgeType == GraphicMemberEdgeTypeConstants.seModelEdgeType ||
                   edgeType == GraphicMemberEdgeTypeConstants.seSilhouetteEdgeType;
        }

        private static LinePoint ExtremePoint(List<LineGeometry> lines, bool horizontal, bool minimum)
        {
            var candidates = new List<LinePoint>();
            foreach (LineGeometry line in lines)
            {
                candidates.Add(new LinePoint { Reference = line.Reference, Axis = line.Axis, X = line.X1, Y = line.Y1 });
                candidates.Add(new LinePoint { Reference = line.Reference, Axis = line.Axis, X = line.X2, Y = line.Y2 });
            }
            int index = SectionGeometryAnalysis.SelectProjectedExtremePoint(
                candidates.Select(point => new[] { point.X, point.Y }).ToArray(), horizontal, minimum);
            return index < 0 ? null : candidates[index];
        }

        private static void PlaceHoleChains(Dimensions dimensions, List<HolePoint> holes,
            LinePoint left, LinePoint right, LinePoint bottom, LinePoint top,
            DVLine2d horizontalAxis, DVLine2d verticalAxis,
            double minX, double maxX, double minY, double maxY,
            string viewType, string modelPath, Action<string> log, ref bool warning)
        {
            if (holes.Count == 0) return;
            List<HolePoint> horizontal = Deduplicate(holes.OrderBy(hole => hole.X).ThenByDescending(hole => hole.Y), hole => hole.X);
            if (horizontal.Count > 0 && horizontalAxis != null && left != null && right != null)
            {
                var chain = new List<LinePoint> { left };
                chain.AddRange(horizontal.Select(hole => new LinePoint { Reference = hole.Reference, X = hole.X, Y = hole.Y }));
                chain.Add(right);
                for (int i = 0; i + 1 < chain.Count; i++)
                    PlaceLinear(dimensions, chain[i], chain[i + 1], horizontalAxis, true,
                        minY - PlateDimensionLayout.InsideOffset, viewType,
                        "vízszintes furatméretlánc " + (i + 1), modelPath, log, ref warning);
            }
            else if (horizontal.Count > 0)
            {
                warning = true;
                log(Error(modelPath, viewType, "vízszintes furatméretlánc", new InvalidOperationException("Nem található vízszintes kontúréltengely vagy szélső kontúrreferencia.")));
            }

            List<HolePoint> vertical = Deduplicate(holes.OrderBy(hole => hole.Y).ThenByDescending(hole => hole.X), hole => hole.Y);
            if (vertical.Count > 0 && verticalAxis != null && bottom != null && top != null)
            {
                var chain = new List<LinePoint> { bottom };
                chain.AddRange(vertical.Select(hole => new LinePoint { Reference = hole.Reference, X = hole.X, Y = hole.Y }));
                chain.Add(top);
                for (int i = 0; i + 1 < chain.Count; i++)
                    PlaceLinear(dimensions, chain[i], chain[i + 1], verticalAxis, false,
                        minX - PlateDimensionLayout.InsideOffset, viewType,
                        "függőleges furatméretlánc " + (i + 1), modelPath, log, ref warning);
            }
            else if (vertical.Count > 0)
            {
                warning = true;
                log(Error(modelPath, viewType, "függőleges furatméretlánc", new InvalidOperationException("Nem található függőleges kontúréltengely vagy szélső kontúrreferencia.")));
            }
        }

        private static List<HolePoint> Deduplicate(IEnumerable<HolePoint> holes, Func<HolePoint, double> coordinate)
        {
            var result = new List<HolePoint>();
            foreach (HolePoint hole in holes)
                if (result.Count == 0 || Math.Abs(coordinate(hole) - coordinate(result[result.Count - 1])) > GeometryTolerance)
                    result.Add(hole);
            return result;
        }

        private static void PlaceDiameterCallouts(Dimensions dimensions, List<HolePoint> holes,
            HashSet<int> labeledDiameters, string viewType, string modelPath, Action<string> log, ref bool warning)
        {
            foreach (HolePoint hole in holes)
            {
                int key = (int)Math.Round(hole.Diameter * 10000.0);
                if (!labeledDiameters.Add(key)) continue;
                Dimension dimension = null;
                try
                {
                    dimension = dimensions.AddCircularDiameter(hole.Reference);
                    try { dimension.TrackAngle = Math.PI / 4.0; }
                    catch (Exception ex)
                    {
                        warning = true;
                        log(Error(modelPath, viewType, "furatátmérő szögének beállítása", ex));
                    }
                }
                catch (Exception ex)
                {
                    labeledDiameters.Remove(key);
                    warning = true;
                    log(Error(modelPath, viewType, "natív furatátmérő létrehozása", ex));
                    if (dimension != null)
                    {
                        try { dimension.Delete(); }
                        catch (Exception cleanup) { log(Error(modelPath, viewType, "hibás furatátméret törlése", cleanup)); }
                    }
                }
            }
        }

        private static void PlaceLinear(Dimensions dimensions, LinePoint first, LinePoint second,
            DVLine2d axisReference, bool horizontal, double target, string viewType, string operation,
            string modelPath, Action<string> log, ref bool warning)
        {
            Dimension dimension = null;
            try
            {
                if (first == null || second == null || first.Reference == null || second.Reference == null || axisReference == null)
                    throw new InvalidOperationException("Hiányzik a méret egyik érvényes geometriai referenciája.");
                dimensions.AxisMode = DimAxisModeConstants.igDimAxisModeExplicit;
                dimensions.Axis = axisReference;
                dimension = dimensions.AddDistanceBetweenObjects(first.Reference, first.X, first.Y, 0.0, true,
                    second.Reference, second.X, second.Y, 0.0, true);
                dimension.MeasurementAxisDirection = false;
                AlignDimensionLine(dimension, horizontal, target);
            }
            catch (Exception ex)
            {
                warning = true;
                log(Error(modelPath, viewType, operation, ex));
                if (dimension != null)
                {
                    try { dimension.Delete(); }
                    catch (Exception cleanup) { log(Error(modelPath, viewType, operation + " / méret törlése", cleanup)); }
                }
            }
        }

        private static void AlignDimensionLine(Dimension dimension, bool horizontal, double target)
        {
            for (int attempt = 0; attempt < 2; attempt++)
            {
                double firstTrack = dimension.TrackDistance;
                double firstPosition = ReadDimensionLinePosition(dimension, horizontal);
                if (Math.Abs(firstPosition - target) <= PositionTolerance) return;
                double probe = firstTrack < 0.0 ? -PlateDimensionLayout.InsideOffset : PlateDimensionLayout.InsideOffset;
                dimension.TrackDistance = firstTrack + probe;
                double secondTrack = dimension.TrackDistance;
                double secondPosition = ReadDimensionLinePosition(dimension, horizontal);
                dimension.TrackDistance = PlateDimensionLayout.TrackForPosition(
                    target, firstTrack, firstPosition, secondTrack, secondPosition);
            }
            if (Math.Abs(ReadDimensionLinePosition(dimension, horizontal) - target) > PositionTolerance)
                throw new InvalidOperationException("A méretvonal nem került a számított rajzlap-koordinátára.");
        }

        private static double ReadDimensionLinePosition(Dimension dimension, bool horizontal)
        {
            DisplayData display = dimension.GetDisplayData();
            if (display != null)
            {
                double longest = 0.0;
                double position = 0.0;
                for (int i = 0, count = display.GetLineCount(); i < count; i++)
                {
                    display.GetLineAtIndex(i, out double x1, out double y1, out _, out double x2, out double y2, out _);
                    double along = horizontal ? Math.Abs(x2 - x1) : Math.Abs(y2 - y1);
                    double across = horizontal ? Math.Abs(y2 - y1) : Math.Abs(x2 - x1);
                    if (across <= GeometryTolerance && along > Math.Max(longest, GeometryTolerance))
                    {
                        longest = along;
                        position = horizontal ? (y1 + y2) / 2.0 : (x1 + x2) / 2.0;
                    }
                }
                if (longest > 0.0) return position;
            }
            throw new InvalidOperationException("A natív méretvonal rajzlap-koordinátája nem olvasható ki a DisplayData adataiból.");
        }

        private static string Error(string modelPath, string viewType, string operation, Exception exception)
        {
            return SolidEdgeWorker.FormatProcessingError(modelPath,
                nameof(SectionDimensioner) + " / " + viewType + " / " + operation, exception);
        }
    }
}
