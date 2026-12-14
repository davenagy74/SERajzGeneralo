using System;
using System.Collections.Generic;
using System.Linq;
using SolidEdgeDraft;
using SolidEdgeFrameworkSupport;

namespace SERajzGeneralo
{
    internal static class PlateDimensioner
    {
        private const double GeometryTolerance = 0.00002;
        private const double PositionTolerance = 0.00005;

        private sealed class LineGeometry
        {
            internal object Reference;
            internal object Axis;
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

        private sealed class HoleGeometry
        {
            internal object Reference;
            internal double X;
            internal double Y;
            internal double Diameter;
            internal double SheetRadius;
        }

        internal static void Apply(Sheet sheet, DrawingView view, DrawingView sideView, string modelPath,
            Action<string> log, Func<string, string, Exception, string> formatError, ref bool warning)
        {
            PlaceThickness((Dimensions)sheet.Dimensions, sideView, modelPath, log, formatError, ref warning);
            PlaceFrontDimensions(sheet, view, modelPath, log, formatError, ref warning);
        }

        private static void PlaceFrontDimensions(Sheet sheet, DrawingView view, string modelPath,
            Action<string> log, Func<string, string, Exception, string> formatError, ref bool warning)
        {
            var lines = ReadOutlineLines(view, modelPath, log, formatError, ref warning);
            var holes = ReadCircles(view, modelPath, log, formatError, ref warning);
            var dimensions = (Dimensions)sheet.Dimensions;
            if (lines.Count == 0)
            {
                warning = true;
                log(modelPath + " | PlateDimensioner.Apply | Nem található méretezhető modellkontúr a főnézetben.");
                return;
            }

            double minX = lines.Min(line => Math.Min(line.X1, line.X2));
            double maxX = lines.Max(line => Math.Max(line.X1, line.X2));
            double minY = lines.Min(line => Math.Min(line.Y1, line.Y2));
            double maxY = lines.Max(line => Math.Max(line.Y1, line.Y2));
            double width = maxX - minX;
            double height = maxY - minY;

            var horizontal = lines.Where(line => line.Height <= GeometryTolerance && line.Width > GeometryTolerance).ToList();
            var vertical = lines.Where(line => line.Width <= GeometryTolerance && line.Height > GeometryTolerance).ToList();
            LineGeometry bottom = FindBoundary(horizontal, minY, width);
            LineGeometry top = FindBoundary(horizontal, maxY, width);
            LineGeometry left = FindBoundary(vertical, minX, height);
            LineGeometry right = FindBoundary(vertical, maxX, height);

            if (width <= GeometryTolerance || height <= GeometryTolerance || bottom == null || top == null || left == null || right == null)
            {
                warning = true;
                log(modelPath + " | PlateDimensioner.Apply | A főnézet kontúrja nem igazolható egyszerű, zárt téglalapként; a befoglaló és furatméretláncok kimaradtak.");
            }
            else
            {
                var interiorHoles = holes.Where(hole => hole.X > minX + GeometryTolerance && hole.X < maxX - GeometryTolerance &&
                    hole.Y > minY + GeometryTolerance && hole.Y < maxY - GeometryTolerance).ToList();
                PlaceLinear(dimensions, left.Reference, minX, minY, true,
                    right.Reference, maxX, minY, true, bottom.Axis, true,
                    PlateDimensionLayout.OverallPosition(minY, interiorHoles.Count > 0),
                    modelPath, "teljes szélesség", log, formatError, ref warning);
                PlaceLinear(dimensions, bottom.Reference, minX, minY, true,
                    top.Reference, minX, maxY, true, left.Axis, false,
                    PlateDimensionLayout.OverallPosition(minX, interiorHoles.Count > 0),
                    modelPath, "teljes magasság", log, formatError, ref warning);
                PlaceHoleChains(dimensions, interiorHoles, bottom, left, minX, maxX, minY, maxY,
                    modelPath, log, formatError, ref warning);
            }

            PlaceDiameterCallouts(dimensions, holes, modelPath, log, formatError, ref warning);
        }

        private static List<LineGeometry> ReadOutlineLines(DrawingView view, string modelPath,
            Action<string> log, Func<string, string, Exception, string> formatError, ref bool warning)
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
                            line.ShowHideEdgeOverride[System.Reflection.Missing.Value] == DVShowHideEdgeOverrideType.DVShowHideEdgeOverrideHide)
                            continue;

                        line.GetStartPoint(out double x1, out double y1);
                        line.GetEndPoint(out double x2, out double y2);
                        view.ViewToSheet(x1, y1, out double sx1, out double sy1);
                        view.ViewToSheet(x2, y2, out double sx2, out double sy2);
                        if (Math.Sqrt(Math.Pow(sx2 - sx1, 2) + Math.Pow(sy2 - sy1, 2)) <= GeometryTolerance)
                            continue;

                        object reference = line.Reference;
                        if (reference == null) continue;
                        result.Add(new LineGeometry { Reference = reference, Axis = line, X1 = sx1, Y1 = sy1, X2 = sx2, Y2 = sy2 });
                    }
                    catch (Exception ex)
                    {
                        warning = true;
                        log(formatError(modelPath, nameof(ReadOutlineLines), ex));
                    }
                }
            }
            catch (Exception ex)
            {
                warning = true;
                log(formatError(modelPath, nameof(ReadOutlineLines), ex));
            }
            return result;
        }

        private static List<HoleGeometry> ReadCircles(DrawingView view, string modelPath,
            Action<string> log, Func<string, string, Exception, string> formatError, ref bool warning)
        {
            var result = new List<HoleGeometry>();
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
                        double diameter = circle.Diameter;
                        view.ViewToSheet(x + diameter / 2.0, y, out double rimX, out double rimY);
                        double dx = rimX - sheetX;
                        double dy = rimY - sheetY;
                        object reference = circle.Reference;
                        if (reference != null)
                            result.Add(new HoleGeometry { Reference = reference, X = sheetX, Y = sheetY,
                                Diameter = diameter, SheetRadius = Math.Sqrt(dx * dx + dy * dy) });
                    }
                    catch (Exception ex)
                    {
                        warning = true;
                        log(formatError(modelPath, nameof(ReadCircles), ex));
                    }
                }
            }
            catch (Exception ex)
            {
                warning = true;
                log(formatError(modelPath, nameof(ReadCircles), ex));
            }
            return result;
        }

        private static bool IsDimensionableEdge(GraphicMemberEdgeTypeConstants edgeType)
        {
            return edgeType == GraphicMemberEdgeTypeConstants.seModelEdgeType ||
                   edgeType == GraphicMemberEdgeTypeConstants.seSilhouetteEdgeType;
        }

        private static LineGeometry FindBoundary(IEnumerable<LineGeometry> candidates, double coordinate, double fullLength)
        {
            return candidates.Where(line => Math.Abs((line.Width > line.Height ? line.MinY : line.MinX) - coordinate) <= GeometryTolerance &&
                    Math.Max(line.Width, line.Height) >= fullLength - 2.0 * GeometryTolerance)
                .OrderByDescending(line => Math.Max(line.Width, line.Height)).FirstOrDefault();
        }

        private static void PlaceThickness(Dimensions dimensions, DrawingView sideView, string modelPath,
            Action<string> log, Func<string, string, Exception, string> formatError, ref bool warning)
        {
            var lines = ReadOutlineLines(sideView, modelPath, log, formatError, ref warning);
            if (lines.Count > 0)
            {
                double minX = lines.Min(line => line.MinX);
                double maxX = lines.Max(line => line.MaxX);
                double minY = lines.Min(line => line.MinY);
                LineGeometry bottom = FindBoundary(
                    lines.Where(line => line.Height <= GeometryTolerance && line.Width > GeometryTolerance),
                    minY, maxX - minX);
                if (bottom != null)
                {
                    Dimension dimension = null;
                    try
                    {
                        dimensions.AxisMode = DimAxisModeConstants.igDimAxisModeExplicit;
                        dimensions.Axis = bottom.Axis;
                        dimension = dimensions.AddLength(bottom.Reference);
                        AlignDimensionLine(dimension, true, minY - PlateDimensionLayout.InsideOffset);
                    }
                    catch (Exception ex)
                    {
                        ReportPlacementFailure(dimension, modelPath, "lemezvastagság",
                            ex, log, formatError, ref warning);
                    }
                    return;
                }
            }
            warning = true;
            log(modelPath + " | PlateDimensioner.PlaceThickness | Az oldalnézet alsó vastagságéle nem azonosítható.");
        }

        private static void PlaceHoleChains(SolidEdgeFrameworkSupport.Dimensions dimensions, List<HoleGeometry> holes,
            LineGeometry bottom, LineGeometry left, double minX, double maxX, double minY, double maxY,
            string modelPath, Action<string> log, Func<string, string, Exception, string> formatError, ref bool warning)
        {
            if (holes.Count == 0) return;

            var horizontalCoordinates = PlateDimensionLayout.BuildDimensionChainCoordinates(minX, maxX, holes.Select(hole => hole.X), GeometryTolerance);
            var horizontalAnchors = new List<HoleGeometry>();
            for (int i = 1; i < horizontalCoordinates.Length - 1; i++)
                horizontalAnchors.Add(holes.OrderBy(hole => Math.Abs(hole.X - horizontalCoordinates[i]))
                    .ThenByDescending(hole => hole.Y).First());

            object bottomReference = bottom.Reference;
            for (int i = 0; i < horizontalAnchors.Count + 1; i++)
            {
                object firstReference = i == 0 ? bottomReference : horizontalAnchors[i - 1].Reference;
                double firstX = i == 0 ? minX : horizontalAnchors[i - 1].X;
                double firstY = i == 0 ? minY : horizontalAnchors[i - 1].Y;
                object secondReference = i == horizontalAnchors.Count ? bottomReference : horizontalAnchors[i].Reference;
                double secondX = i == horizontalAnchors.Count ? maxX : horizontalAnchors[i].X;
                double secondY = i == horizontalAnchors.Count ? minY : horizontalAnchors[i].Y;
                PlaceLinear(dimensions, firstReference, firstX, firstY, true,
                    secondReference, secondX, secondY, true,
                    bottom.Axis, true, minY - PlateDimensionLayout.InsideOffset,
                    modelPath, "vízszintes furatméretlánc", log, formatError, ref warning);
            }

            var verticalCoordinates = PlateDimensionLayout.BuildDimensionChainCoordinates(minY, maxY, holes.Select(hole => hole.Y), GeometryTolerance);
            var verticalAnchors = new List<HoleGeometry>();
            for (int i = 1; i < verticalCoordinates.Length - 1; i++)
                verticalAnchors.Add(holes.OrderBy(hole => Math.Abs(hole.Y - verticalCoordinates[i]))
                    .ThenByDescending(hole => hole.X).First());

            object leftReference = left.Reference;
            for (int i = 0; i < verticalAnchors.Count + 1; i++)
            {
                object firstReference = i == 0 ? leftReference : verticalAnchors[i - 1].Reference;
                double firstX = i == 0 ? minX : verticalAnchors[i - 1].X;
                double firstY = i == 0 ? minY : verticalAnchors[i - 1].Y;
                object secondReference = i == verticalAnchors.Count ? leftReference : verticalAnchors[i].Reference;
                double secondX = i == verticalAnchors.Count ? minX : verticalAnchors[i].X;
                double secondY = i == verticalAnchors.Count ? maxY : verticalAnchors[i].Y;
                PlaceLinear(dimensions, firstReference, firstX, firstY, true,
                    secondReference, secondX, secondY, true,
                    left.Axis, false, minX - PlateDimensionLayout.InsideOffset,
                    modelPath, "függőleges furatméretlánc", log, formatError, ref warning);
            }
        }

        private static void PlaceHoleAnnotations(Sheet sheet, Dimensions dimensions, List<HoleGeometry> holes,
            string modelPath, Action<string> log, Func<string, string, Exception, string> formatError, ref bool warning)
        {
            if (holes.Count == 0) return;
            var centers = new List<HoleGeometry>();
            foreach (HoleGeometry hole in holes.OrderByDescending(h => h.SheetRadius))
                if (!centers.Any(h => Math.Abs(h.X - hole.X) <= GeometryTolerance && Math.Abs(h.Y - hole.Y) <= GeometryTolerance))
                    centers.Add(hole);

            try
            {
                var marks = (CenterMarks)sheet.CenterMarks;
                var axes = (CenterLines)sheet.CenterLines;
                DimensionStyle style = dimensions.Style;
                if (style != null)
                {
                    marks.Style = style;
                    axes.Style = style;
                }

                foreach (HoleGeometry hole in centers)
                {
                    CenterMark mark = null;
                    try
                    {
                        mark = marks.Add(hole.X, hole.Y, 0.0);
                        mark.SetCenter(hole.Reference, hole.X, hole.Y, 0.0, true);
                    }
                    catch (Exception ex)
                    {
                        warning = true;
                        log(formatError(modelPath, "CenterMark.SetCenter / CenterMarks.Add", ex));
                        if (mark != null)
                        {
                            try { mark.Delete(); }
                            catch (Exception cleanup) { log(formatError(modelPath, "CenterMark.Delete", cleanup)); }
                        }
                    }
                }
                PlaceHoleAxes(axes, centers, horizontal: true, modelPath, log, formatError, ref warning);
                PlaceHoleAxes(axes, centers, horizontal: false, modelPath, log, formatError, ref warning);
            }
            catch (Exception ex)
            {
                warning = true;
                log(formatError(modelPath, nameof(PlaceHoleAnnotations), ex));
            }
        }

        private static void PlaceHoleAxes(CenterLines axes, List<HoleGeometry> centers, bool horizontal,
            string modelPath, Action<string> log, Func<string, string, Exception, string> formatError, ref bool warning)
        {
            Func<HoleGeometry, double> across = h => horizontal ? h.Y : h.X;
            Func<HoleGeometry, double> along = h => horizontal ? h.X : h.Y;
            var ordered = centers.OrderBy(across).ToList();
            for (int start = 0; start < ordered.Count;)
            {
                int end = start + 1;
                while (end < ordered.Count && across(ordered[end]) - across(ordered[start]) <= GeometryTolerance)
                    end++;
                if (end - start > 1)
                {
                    var row = ordered.GetRange(start, end - start).OrderBy(along).ToList();
                    HoleGeometry first = row[0];
                    HoleGeometry last = row[row.Count - 1];
                    try
                    {
                        // A szélső kontúrpontokig tart, így mindkét szélső furat középpontján áthalad.
                        axes.AddByStartEnd(first.Reference,
                            first.X - (horizontal ? first.SheetRadius : 0.0),
                            first.Y - (horizontal ? 0.0 : first.SheetRadius), 0.0, false,
                            last.Reference, last.X + (horizontal ? last.SheetRadius : 0.0),
                            last.Y + (horizontal ? 0.0 : last.SheetRadius), 0.0, false);
                    }
                    catch (Exception ex)
                    {
                        warning = true;
                        log(formatError(modelPath, "CenterLines.AddByStartEnd", ex));
                    }
                }
                start = end;
            }
        }

        private static void PlaceDiameterCallouts(SolidEdgeFrameworkSupport.Dimensions dimensions, List<HoleGeometry> holes,
            string modelPath, Action<string> log, Func<string, string, Exception, string> formatError, ref bool warning)
        {
            var labeledDiameters = new List<double>();
            foreach (HoleGeometry circle in holes.OrderByDescending(hole => DiameterLabelClearance(hole, holes)))
            {
                if (labeledDiameters.Any(diameter => Math.Abs(diameter - circle.Diameter) <= Math.Max(GeometryTolerance, circle.Diameter * 0.0001)))
                    continue;
                try
                {
                    Dimension dimension = dimensions.AddCircularDiameter(circle.Reference);
                    labeledDiameters.Add(circle.Diameter);
                    try
                    {
                        dimension.TrackAngle = Math.PI / 4.0;
                    }
                    catch (Exception ex)
                    {
                        warning = true;
                        log(formatError(modelPath, "Dimension.TrackAngle", ex));
                    }
                }
                catch (Exception ex)
                {
                    warning = true;
                    log(formatError(modelPath, nameof(PlaceDiameterCallouts), ex));
                }
            }
        }

        private static double DiameterLabelClearance(HoleGeometry circle, List<HoleGeometry> holes)
        {
            double offset = PlateDimensionLayout.InsideOffset / Math.Sqrt(2.0);
            double clearance = double.PositiveInfinity;
            foreach (HoleGeometry other in holes)
            {
                if (Math.Abs(other.X - circle.X) <= GeometryTolerance &&
                    Math.Abs(other.Y - circle.Y) <= GeometryTolerance)
                    continue;
                double dx = other.X - (circle.X + offset);
                double dy = other.Y - (circle.Y + offset);
                clearance = Math.Min(clearance, dx * dx + dy * dy);
            }
            return clearance;
        }

        private static void PlaceLinear(SolidEdgeFrameworkSupport.Dimensions dimensions,
            object firstReference, double firstX, double firstY, bool firstIsKeyPoint,
            object secondReference, double secondX, double secondY, bool secondIsKeyPoint,
            object axisReference, bool horizontal, double target, string modelPath, string operation,
            Action<string> log, Func<string, string, Exception, string> formatError, ref bool warning)
        {
            Dimension dimension = null;
            try
            {
                dimensions.AxisMode = DimAxisModeConstants.igDimAxisModeExplicit;
                dimensions.Axis = axisReference;
                dimension = dimensions.AddDistanceBetweenObjects(
                    firstReference, firstX, firstY, 0.0, firstIsKeyPoint,
                    secondReference, secondX, secondY, 0.0, secondIsKeyPoint);
                dimension.MeasurementAxisDirection = false; // Az explicit kontúrélllel párhuzamos mérés.
                AlignDimensionLine(dimension, horizontal, target);
            }
            catch (Exception ex)
            {
                ReportPlacementFailure(dimension, modelPath, operation, ex, log, formatError, ref warning);
            }
        }

        private static void ReportPlacementFailure(Dimension dimension, string modelPath, string operation,
            Exception exception, Action<string> log, Func<string, string, Exception, string> formatError, ref bool warning)
        {
            warning = true;
            log(formatError(modelPath, operation, exception));
            if (dimension == null)
                return;
            try { dimension.Delete(); }
            catch (Exception ex) { log(formatError(modelPath, operation + " / Dimension.Delete", ex)); }
        }

        private static void AlignDimensionLine(Dimension dimension, bool horizontal, double target)
        {
            // A TrackDistance a méret saját origójához viszonyít. A megjelenített
            // méretvonal két leolvasása az irányt és az esetleges léptékezést is megadja.
            for (int attempt = 0; attempt < 2; attempt++)
            {
                double firstTrack = dimension.TrackDistance;
                double firstPosition = ReadDimensionLinePosition(dimension, horizontal);
                if (Math.Abs(firstPosition - target) <= PositionTolerance)
                    return;

                // Az origó oldalt váltva változhat. A próba maradjon a kiinduló oldalon.
                double probe = firstTrack < 0.0 ? -PlateDimensionLayout.InsideOffset : PlateDimensionLayout.InsideOffset;
                dimension.TrackDistance = firstTrack + probe;
                double secondTrack = dimension.TrackDistance;
                double secondPosition = ReadDimensionLinePosition(dimension, horizontal);
                dimension.TrackDistance = PlateDimensionLayout.TrackForPosition(
                    target, firstTrack, firstPosition, secondTrack, secondPosition);
            }
            if (Math.Abs(ReadDimensionLinePosition(dimension, horizontal) - target) > PositionTolerance)
                throw new InvalidOperationException("A méretvonal nem került a kiszámított rajzlap-pozícióra.");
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
                if (longest > 0.0)
                    return position;
            }
            throw new InvalidOperationException("A natív méretvonal rajzlap-koordinátája nem olvasható ki.");
        }
    }
}
