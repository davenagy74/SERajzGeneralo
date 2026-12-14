using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace SERajzGeneralo
{
    public partial class SolidEdgeWorker
    {
        private class EdgeInfo
        {
            public double[] P1;
            public double[] P2;
            public double[] Dir;
            public double Len;
        }

        private class FaceInfo
        {
            public double Area;
            public double[] Normal;
            public List<EdgeInfo> Edges = new List<EdgeInfo>();
        }
        private void AnalyzeGeometry(dynamic partDoc, string modelPath, WorkMode mode, out double[] sortedDimsMm, out int bestOrientation,
            out bool rotateMainView, out SectionGeometryResult sectionGeometry)
        {
            bestOrientation = (int)SolidEdgeDraft.ViewOrientationConstants.igTopView;
            rotateMainView = false;
            sectionGeometry = null;
            sortedDimsMm = new double[] { 100, 100, 10 };

            SolidEdgeGeometry.Body body = GetMainBody(partDoc);
            if (body == null)
                throw new Exception("A modell nem tartalmaz érvényes 3D testet (Body)!");

            List<FaceInfo> faceList = new List<FaceInfo>();
            List<EdgeInfo> bodyEdges = new List<EdgeInfo>();
            List<double[]> vertices = new List<double[]>();
            List<double[]> edgeEndpointPairs = new List<double[]>();
            bool sectionBreakGeometryComplete = true;

            // 1. Síklapok és éleik kigyűjtése
            try
            {
                var planarFaces = (SolidEdgeGeometry.Faces)body.Faces[SolidEdgeGeometry.FeatureTopologyQueryTypeConstants.igQueryPlane];
                for (int i = 1; i <= planarFaces.Count; i++)
                {
                    try
                    {
                        var f = (SolidEdgeGeometry.Face)planarFaces.Item(i);
                        FaceInfo fi = new FaceInfo { Area = f.Area };
                        var fEdges = (SolidEdgeGeometry.Edges)f.Edges;

                        for (int j = 1; j <= fEdges.Count; j++)
                        {
                            try
                            {
                                var fe = (SolidEdgeGeometry.Edge)fEdges.Item(j);
                                Array p1 = new double[3];
                                Array p2 = new double[3];
                                fe.GetEndPoints(ref p1, ref p2);

                                double[] v1 = { (double)p1.GetValue(0), (double)p1.GetValue(1), (double)p1.GetValue(2) };
                                double[] v2 = { (double)p2.GetValue(0), (double)p2.GetValue(1), (double)p2.GetValue(2) };
                                double[] d = Sub(v2, v1);
                                double l = Length(d);

                                if (l > 1e-4)
                                {
                                    fi.Edges.Add(new EdgeInfo { P1 = v1, P2 = v2, Dir = Normalize(d), Len = l });
                                }
                            }
                            catch { }
                        }

                        if (fi.Edges.Count >= 2)
                        {
                            EdgeInfo e0 = fi.Edges.OrderByDescending(e => e.Len).First();
                            EdgeInfo bestE1 = null;
                            double bestCrossScore = -1;

                            foreach (var e1 in fi.Edges)
                            {
                                double sinAngle = Length(Cross(e0.Dir, e1.Dir));
                                if (sinAngle > 0.1)
                                {
                                    double score = sinAngle * e1.Len;
                                    if (score > bestCrossScore)
                                    {
                                        bestCrossScore = score;
                                        bestE1 = e1;
                                    }
                                }
                            }

                            if (bestE1 != null)
                                fi.Normal = Normalize(Cross(e0.Dir, bestE1.Dir));
                        }

                        faceList.Add(fi);
                    }
                    catch { sectionBreakGeometryComplete = false; }
                }
            }
            catch { sectionBreakGeometryComplete = false; }

            // 2. A 3D test összes élének és csúcspontjának kigyűjtése
            try
            {
                var allEdges = (SolidEdgeGeometry.Edges)body.Edges[SolidEdgeGeometry.FeatureTopologyQueryTypeConstants.igQueryAll];
                for (int i = 1; i <= allEdges.Count; i++)
                {
                    try
                    {
                        var edge = (SolidEdgeGeometry.Edge)allEdges.Item(i);
                        Array p1 = new double[3];
                        Array p2 = new double[3];
                        edge.GetEndPoints(ref p1, ref p2);

                        double[] v1 = { (double)p1.GetValue(0), (double)p1.GetValue(1), (double)p1.GetValue(2) };
                        double[] v2 = { (double)p2.GetValue(0), (double)p2.GetValue(1), (double)p2.GetValue(2) };
                        vertices.Add(v1);
                        vertices.Add(v2);
                        edgeEndpointPairs.Add(v1);
                        edgeEndpointPairs.Add(v2);

                        double[] d = Sub(v2, v1);
                        double l = Length(d);
                        if (l > 1e-4)
                        {
                            bodyEdges.Add(new EdgeInfo { P1 = v1, P2 = v2, Dir = Normalize(d), Len = l });
                        }
                    }
                    catch { sectionBreakGeometryComplete = false; }
                }
            }
            catch { sectionBreakGeometryComplete = false; }

            double[] uAxis = null, vAxis = null, nAxis = null;

            // =================================================================
            // A) LEMEZ MÓD: Merőleges (90 fokos) bázisél-párok keresése
            // =================================================================
            if (mode == WorkMode.Lemez)
            {
                FaceInfo bestFace = faceList.Where(f => f.Normal != null).OrderByDescending(f => f.Area).FirstOrDefault();
                if (bestFace != null && vertices.Count >= 2)
                {
                    nAxis = bestFace.Normal;
                    double bestScore = -1;

                    foreach (var candEdge in bestFace.Edges.Where(e => e.Len > 0.001))
                    {
                        double[] candU = Normalize(Sub(candEdge.Dir, Mul(nAxis, Dot(candEdge.Dir, nAxis))));
                        if (Length(candU) < 0.5) continue;
                        double[] candV = Normalize(Cross(nAxis, candU));

                        double lenU = 0, lenV = 0;
                        foreach (var e in bestFace.Edges)
                        {
                            if (Math.Abs(Dot(e.Dir, candU)) > 0.998) lenU += e.Len;
                            else if (Math.Abs(Dot(e.Dir, candV)) > 0.998) lenV += e.Len;
                        }

                        bool hasOrthoPair = (lenU > 0.002 && lenV > 0.002);
                        double score = (hasOrthoPair ? 1000.0 : 0.0) + lenU + lenV;

                        if (score > bestScore)
                        {
                            bestScore = score;
                            uAxis = candU;
                            vAxis = candV;
                        }
                    }

                    if (uAxis != null && vAxis != null)
                    {
                        GetSpans(vertices, uAxis, vAxis, nAxis, out double sU, out double sV, out double sN);
                        if (sV > sU)
                        {
                            var tmpAx = uAxis; uAxis = vAxis; vAxis = tmpAx;
                            double tmpS = sU; sU = sV; sV = tmpS;
                        }
                        sortedDimsMm = new double[] { sU * 1000.0, sV * 1000.0, sN * 1000.0 };
                    }
                }
            }
            // =================================================================
            // B) ELEM (SZELVÉNY) MÓD: Valós kihúzási (extrudálási) tengely keresése
            // =================================================================
            else if (mode == WorkMode.Elem && vertices.Count >= 2)
            {
                List<double[][]> candidateFrames = new List<double[][]>
                {
                    new double[][] { new double[] { 1, 0, 0 }, new double[] { 0, 1, 0 }, new double[] { 0, 0, 1 } }
                };

                foreach (var fi in faceList.Where(f => f.Normal != null).OrderByDescending(f => f.Area).Take(6))
                {
                    foreach (var e in fi.Edges.OrderByDescending(x => x.Len).Take(3))
                    {
                        double[] ax1 = Normalize(Sub(e.Dir, Mul(fi.Normal, Dot(e.Dir, fi.Normal))));
                        if (Length(ax1) > 0.5)
                        {
                            double[] ax2 = Normalize(Cross(fi.Normal, ax1));
                            candidateFrames.Add(new double[][] { ax1, ax2, fi.Normal });
                        }
                    }
                }

                double[][] bestFrame = candidateFrames[0];
                double bestFrameSupport = -1;

                foreach (var frame in candidateFrames)
                {
                    double support = 0;
                    foreach (var e in bodyEdges)
                    {
                        if (Math.Abs(Dot(e.Dir, frame[0])) > 0.998 ||
                            Math.Abs(Dot(e.Dir, frame[1])) > 0.998 ||
                            Math.Abs(Dot(e.Dir, frame[2])) > 0.998)
                        {
                            support += e.Len;
                        }
                    }
                    if (support > bestFrameSupport)
                    {
                        bestFrameSupport = support;
                        bestFrame = frame;
                    }
                }

                GetSpans(vertices, bestFrame[0], bestFrame[1], bestFrame[2], out double sp0, out double sp1, out double sp2);
                double[] spans = { sp0, sp1, sp2 };

                int extrudeIdx = 0;
                double bestExtrudeScore = -1;

                for (int k = 0; k < 3; k++)
                {
                    double[] ax = bestFrame[k];
                    double spanK = Math.Max(spans[k], 1e-4);

                    int fullSpanEdges = bodyEdges.Count(e => Math.Abs(Dot(e.Dir, ax)) > 0.998 && e.Len >= spanK * 0.45);
                    int parallelFaces = faceList.Count(f => f.Normal != null && Math.Abs(Dot(f.Normal, ax)) < 0.02);
                    double parallelArea = faceList.Where(f => f.Normal != null && Math.Abs(Dot(f.Normal, ax)) < 0.02).Sum(f => f.Area);

                    double score = (fullSpanEdges * 15.0) + (parallelFaces * 8.0) + (parallelArea * 1000.0);
                    if (score > bestExtrudeScore)
                    {
                        bestExtrudeScore = score;
                        extrudeIdx = k;
                    }
                }

                uAxis = bestFrame[extrudeIdx];
                double lenMm = spans[extrudeIdx] * 1000.0;

                int c1 = (extrudeIdx + 1) % 3;
                int c2 = (extrudeIdx + 2) % 3;

                if (spans[c1] >= spans[c2])
                {
                    vAxis = bestFrame[c1];
                    nAxis = bestFrame[c2];
                }
                else
                {
                    vAxis = bestFrame[c2];
                    nAxis = bestFrame[c1];
                }

                double axisASupportArea = faceList.Where(f => f.Normal != null &&
                    Math.Abs(Dot(f.Normal, bestFrame[c1])) > 0.98).Sum(f => f.Area);
                double axisBSupportArea = faceList.Where(f => f.Normal != null &&
                    Math.Abs(Dot(f.Normal, bestFrame[c2])) > 0.98).Sum(f => f.Area);
                bool orientationIsCertain;
                int verticalAxisIndex = SectionGeometryAnalysis.SelectVerticalAxis(
                    axisASupportArea, axisBSupportArea, bestFrame[c1], bestFrame[c2], out orientationIsCertain);

                if (orientationIsCertain)
                {
                    vAxis = bestFrame[verticalAxisIndex == 0 ? c1 : c2];
                    nAxis = bestFrame[verticalAxisIndex == 0 ? c2 : c1];
                }
                else
                {
                    verticalAxisIndex = spans[c1] >= spans[c2] ? 0 : 1;
                    vAxis = bestFrame[verticalAxisIndex == 0 ? c1 : c2];
                    nAxis = bestFrame[verticalAxisIndex == 0 ? c2 : c1];
                    log("FIGYELMEZTETÉS – A szelvény természetes álló tájolása a felületek alapján nem határozható meg egyértelműen; a korábbi befoglaló méret szerinti tájolás marad.");
                }

                double crossMaxMm = Math.Max(spans[c1], spans[c2]) * 1000.0;
                double crossMinMm = Math.Min(spans[c1], spans[c2]) * 1000.0;

                sortedDimsMm = new double[] { lenMm, crossMaxMm, crossMinMm };

                double minStation = vertices.Min(point => Dot(point, uAxis));
                double maxStation = vertices.Max(point => Dot(point, uAxis));
                bool requiresTopView = SectionGeometryAnalysis.HasInteriorNonLongitudinalEdges(
                    edgeEndpointPairs, point => Dot(point, uAxis), minStation, maxStation,
                    Math.Max((maxStation - minStation) * 1e-5, 1e-6));
                double heightMm = spans[verticalAxisIndex == 0 ? c1 : c2] * 1000.0;
                double widthMm = spans[verticalAxisIndex == 0 ? c2 : c1] * 1000.0;

                sectionGeometry = new SectionGeometryResult
                {
                    VerticalCrossAxisIndex = verticalAxisIndex,
                    OrientationIsCertain = orientationIsCertain,
                    RequiresTopView = requiresTopView,
                    HeightMm = heightMm,
                    WidthMm = widthMm,
                    LongitudinalAxis = (double[])uAxis.Clone(),
                    VerticalAxis = (double[])vAxis.Clone(),
                    WidthAxis = (double[])nAxis.Clone()
                };
                if (ExperimentalViewBreaksEnabled)
                {
                    double[] stationStartPoint = (double[])vertices.OrderBy(point => Math.Abs(Dot(point, uAxis) - minStation)).First().Clone();
                    double[] stationDelta = Mul(uAxis, maxStation - minStation);
                    double featureClearance = Math.Max(0.010, Math.Max(heightMm, widthMm) / 2000.0);
                    sectionGeometry.MinStation = minStation;
                    sectionGeometry.MaxStation = maxStation;
                    sectionGeometry.LongitudinalStartPoint = stationStartPoint;
                    sectionGeometry.LongitudinalEndPoint = new[] { stationStartPoint[0] + stationDelta[0],
                        stationStartPoint[1] + stationDelta[1], stationStartPoint[2] + stationDelta[2] };
                    sectionGeometry.BreakAnalysisReliable = sectionBreakGeometryComplete && edgeEndpointPairs.Count >= 4;
                    sectionGeometry.ProtectedStationIntervals = SectionBreakPlanner.FindProtectedIntervals(
                        edgeEndpointPairs, point => Dot(point, uAxis), minStation, maxStation, featureClearance);
                }
            }

            if (uAxis == null || nAxis == null)
            {
                Array minRange = Array.CreateInstance(typeof(double), 3);
                Array maxRange = Array.CreateInstance(typeof(double), 3);
                body.GetExactRange(ref minRange, ref maxRange);

                double dx = ((double)maxRange.GetValue(0) - (double)minRange.GetValue(0)) * 1000.0;
                double dy = ((double)maxRange.GetValue(1) - (double)minRange.GetValue(1)) * 1000.0;
                double dz = ((double)maxRange.GetValue(2) - (double)minRange.GetValue(2)) * 1000.0;

                if (mode == WorkMode.Elem)
                {
                    if (dz <= dx && dz <= dy) bestOrientation = (int)SolidEdgeDraft.ViewOrientationConstants.igTopView;
                    else if (dy <= dx && dy <= dz) bestOrientation = (int)SolidEdgeDraft.ViewOrientationConstants.igFrontView;
                    else bestOrientation = (int)SolidEdgeDraft.ViewOrientationConstants.igRightView;
                }
                else
                {
                    if (dz <= dx && dz <= dy) bestOrientation = 5;
                    else if (dy <= dx && dy <= dz) bestOrientation = 1;
                    else bestOrientation = 4;
                }

                sortedDimsMm = new double[] { dx, dy, dz };
                Array.Sort(sortedDimsMm);
                Array.Reverse(sortedDimsMm);
                return;
            }

            double nx = Math.Abs(nAxis[0]), ny = Math.Abs(nAxis[1]), nz = Math.Abs(nAxis[2]);
            if (mode == WorkMode.Elem)
            {
                if (nz >= nx && nz >= ny)
                    bestOrientation = (int)SolidEdgeDraft.ViewOrientationConstants.igTopView;
                else if (ny >= nx && ny >= nz)
                    bestOrientation = (int)SolidEdgeDraft.ViewOrientationConstants.igFrontView;
                else
                    bestOrientation = (int)SolidEdgeDraft.ViewOrientationConstants.igRightView;

                double[] pageHorizontal = bestOrientation == (int)SolidEdgeDraft.ViewOrientationConstants.igTopView
                    ? new[] { 1.0, 0.0, 0.0 }
                    : bestOrientation == (int)SolidEdgeDraft.ViewOrientationConstants.igFrontView
                        ? new[] { 1.0, 0.0, 0.0 } : new[] { 0.0, 1.0, 0.0 };
                double[] pageVertical = bestOrientation == (int)SolidEdgeDraft.ViewOrientationConstants.igTopView
                    ? new[] { 0.0, 1.0, 0.0 } : new[] { 0.0, 0.0, 1.0 };
                rotateMainView = SectionGeometryAnalysis.RequiresQuarterTurn(vAxis, pageHorizontal, pageVertical);
            }
            else if (nz >= nx && nz >= ny)
            {
                bestOrientation = 5;
                rotateMainView = Math.Abs(uAxis[1]) > Math.Abs(uAxis[0]);
            }
            else if (ny >= nx && ny >= nz)
            {
                bestOrientation = 1;
                rotateMainView = Math.Abs(uAxis[2]) > Math.Abs(uAxis[0]);
            }
            else
            {
                bestOrientation = 4;
                rotateMainView = Math.Abs(uAxis[2]) > Math.Abs(uAxis[1]);
            }

            if (mode == WorkMode.Elem)
            {
                int rotationDegrees = rotateMainView ? 90 : 0;
                if (sectionGeometry != null) sectionGeometry.RotationDegrees = rotationDegrees;
                log($"{Path.GetFileName(modelPath)} -> Szelvénytengelyek: kihúzási={FormatAxis(uAxis)}, álló={FormatAxis(vAxis)}, szélességi={FormatAxis(nAxis)}; forgatás={rotationDegrees}°; nézet={Enum.GetName(typeof(SolidEdgeDraft.ViewOrientationConstants), bestOrientation)}; álló irány bizonyossága={(sectionGeometry != null && sectionGeometry.OrientationIsCertain ? "biztos" : "bizonytalan") }.");
            }
        }

        private static string FormatAxis(double[] axis) => axis == null ? "ismeretlen" :
            $"({axis[0]:0.###};{axis[1]:0.###};{axis[2]:0.###})";

        private void GetSpans(List<double[]> pts, double[] ax1, double[] ax2, double[] ax3, out double s1, out double s2, out double s3)
        {
            double min1 = double.MaxValue, max1 = double.MinValue;
            double min2 = double.MaxValue, max2 = double.MinValue;
            double min3 = double.MaxValue, max3 = double.MinValue;

            foreach (var p in pts)
            {
                double d1 = Dot(p, ax1);
                double d2 = Dot(p, ax2);
                double d3 = Dot(p, ax3);
                if (d1 < min1) min1 = d1; if (d1 > max1) max1 = d1;
                if (d2 < min2) min2 = d2; if (d2 > max2) max2 = d2;
                if (d3 < min3) min3 = d3; if (d3 > max3) max3 = d3;
            }

            s1 = max1 - min1;
            s2 = max2 - min2;
            s3 = max3 - min3;
        }

        private SolidEdgeGeometry.Body GetMainBody(dynamic partDoc)
        {
            try
            {
                if (partDoc.Models != null && partDoc.Models.Count > 0)
                    return (SolidEdgeGeometry.Body)partDoc.Models.Item(1).Body;
            }
            catch { }

            try
            {
                if (partDoc.ConstructionModels != null && partDoc.ConstructionModels.Count > 0)
                    return (SolidEdgeGeometry.Body)partDoc.ConstructionModels.Item(1).Body;
            }
            catch { }

            return null;
        }
        private static double[] Sub(double[] a, double[] b) => new double[] { a[0] - b[0], a[1] - b[1], a[2] - b[2] };
        private static double[] Mul(double[] a, double s) => new double[] { a[0] * s, a[1] * s, a[2] * s };
        private static double Dot(double[] a, double[] b) => a[0] * b[0] + a[1] * b[1] + a[2] * b[2];
        private static double Length(double[] a) => Math.Sqrt(Dot(a, a));
        private static double[] Normalize(double[] a) { double l = Length(a); return l > 0 ? new double[] { a[0] / l, a[1] / l, a[2] / l } : a; }
        private static double[] Cross(double[] a, double[] b) => new double[] { a[1] * b[2] - a[2] * b[1], a[2] * b[0] - a[0] * b[2], a[0] * b[1] - a[1] * b[0] };
    }
}
