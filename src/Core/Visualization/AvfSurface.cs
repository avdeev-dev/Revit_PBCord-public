using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Analysis;

namespace PBCord {
    // Experimental: analytical surfaces of intersection solids, already in host coordinates.
    internal static class AvfSurface {
        const string Prefix = "PBCord surface RGB ";
        const string Description = "PBCord intersection surface preview v1";
        internal static bool Owns(AnalysisResultSchema schema) {
            return (schema.Name == "PBCord violation" && schema.Description == "1 = detected violation; point preview") ||
                (schema.Name.StartsWith(Prefix, StringComparison.Ordinal) && schema.Description == Description);
        }
        internal static string Draw(Document doc, View view, IEnumerable<LhPart> parts, bool projection = false) {
            double plane = projection ? ProjectionPlane(doc, view) : 0;
            var manager = SpatialFieldManager.GetSpatialFieldManager(view);
            if (manager != null) {
                var ids = manager.GetRegisteredResults().ToList();
                if (ids.Count == 0 || ids.Any(i => { using (var s = manager.GetResultSchema(i)) return !Owns(s); }))
                    throw new InvalidOperationException("AVF: неопознанный менеджер; существующие данные не изменены.");
            }
            var groups = parts.Where(p => p.Solid != null && p.Src != null)
                .GroupBy(p => (p.Src.R, p.Src.G, p.Src.B)).ToList();
            if (groups.Count == 0 && manager == null) return "AVF Surface: нет участков.";
            int faces = 0, skipped = 0, samples = 0, emptyParts = 0;
            using (var t = new Transaction(doc, "PBCord — AVF Surface")) {
                if (t.Start() != TransactionStatus.Started) throw new InvalidOperationException("AVF Surface: транзакция не начата.");
                if (manager == null) manager = SpatialFieldManager.CreateSpatialFieldManager(view, 1);
                else manager.Clear();
                foreach (var group in groups) {
                    var rgb = group.Key;
                    string key = $"{rgb.Item1:X2}{rgb.Item2:X2}{rgb.Item3:X2}";
                    string name = Prefix + key;
                    string styleName = name + " v2";
                    var style = new FilteredElementCollector(doc).OfClass(typeof(AnalysisDisplayStyle)).Cast<AnalysisDisplayStyle>().FirstOrDefault(x => x.Name == styleName);
                    if (style == null) {
                        using (var settings = new AnalysisDisplayColoredSurfaceSettings())
                        using (var colors = new AnalysisDisplayColorSettings())
                        using (var legend = new AnalysisDisplayLegendSettings()) {
                            settings.ShowGridLines = false;
                            colors.MinColor = new Color(rgb.Item1, rgb.Item2, rgb.Item3);
                            colors.MaxColor = new Color(rgb.Item1, rgb.Item2, rgb.Item3);
                            legend.ShowLegend = false;
                            style = AnalysisDisplayStyle.CreateAnalysisDisplayStyle(doc, styleName, settings, colors, legend);
                        }
                    }
                    using (var schema = new AnalysisResultSchema(name, Description)) {
                        schema.AnalysisDisplayStyleId = style.Id;
                        int result = -1;
                        foreach (int id in manager.GetRegisteredResults()) {
                            using (var old = manager.GetResultSchema(id)) if (old.Name == name && old.Description == Description) { result = id; break; }
                        }
                        if (result < 0) result = manager.RegisterResult(schema); else manager.SetResultSchema(result, schema);
                        foreach (var part in group) {
                            var bodies = projection ? ProjectionBodies(doc, part, plane) : new List<Solid> { part.Solid };
                            if (bodies.Count == 0) emptyParts++;
                            foreach (var body in bodies) foreach (Face face in body.Faces) {
                            if (projection && (!(face is PlanarFace pf) || pf.FaceNormal.Z < 0.99)) continue;
                            var uv = new List<UV>();
                            try {
                                var mesh = face.Triangulate();
                                for (int i = 0; i < mesh.NumTriangles; i++) {
                                    var tri = mesh.get_Triangle(i);
                                    for (int j = 0; j < 3; j++) {
                                        var hit = face.Project(tri.get_Vertex(j));
                                        if (hit != null && !uv.Any(q => Math.Abs(q.U-hit.UVPoint.U)<1e-8 && Math.Abs(q.V-hit.UVPoint.V)<1e-8)) uv.Add(hit.UVPoint);
                                    }
                                }
                            } catch { skipped++; continue; }
                            if (uv.Count < 3) { skipped++; continue; }
                            if (faces >= 10000 || samples + uv.Count > 200000) throw new InvalidOperationException("AVF Surface: превышен лимит графики; уменьшите область проверки.");
                            using (var sub = new SubTransaction(doc)) {
                                if (sub.Start() != TransactionStatus.Started) throw new InvalidOperationException("AVF Surface: не начата подтранзакция.");
                                try {
                                    int primitive = manager.AddSpatialFieldPrimitive(face, projection ? Transform.Identity : Transform.CreateTranslation(view.ViewDirection.Normalize().Multiply(2.0 / 304.8)));
                                    var values = uv.Select(p => new ValueAtPoint(new List<double> { 1.0 })).ToList();
                                    manager.UpdateSpatialFieldPrimitive(primitive, new FieldDomainPointsByUV(uv), new FieldValues(values), result);
                                } catch (Autodesk.Revit.Exceptions.ArgumentException) { sub.RollBack(); skipped++; continue; }
                                if (sub.Commit() != TransactionStatus.Committed) throw new InvalidOperationException("AVF Surface: поверхность не зафиксирована.");
                                faces++; samples += uv.Count;
                            }
                            }
                        }
                    }
                }
                if (groups.Count > 0 && faces == 0) throw new InvalidOperationException("AVF: ни одна грань не зарегистрирована; прежние результаты сохранены.");
                if (!manager.GetRegisteredResults().Any()) using (var schema = new AnalysisResultSchema("PBCord violation", "1 = detected violation; point preview")) manager.RegisterResult(schema);
                if (t.Commit() != TransactionStatus.Committed) throw new InvalidOperationException("AVF Surface: транзакция не зафиксирована.");
            }
            return $"AVF {(projection ? "Projection" : "Surface")}: граней {faces}, пропущено {skipped}, UV-точек {samples}, цветов {groups.Count}. Режим: {view.DisplayStyle}. Участков без контура {emptyParts}. " + (projection ? $"Плоскость Z={plane * 0.3048:F3} м; " : "Смещение 2 мм; ") + "Видимость не подтверждена.";
        }
        // A finite top clip is required; do not silently move geometry outside the view range.
        static double ProjectionPlane(Document doc, View view) {
            if (!(view is ViewPlan plan) || view.ViewDirection.Normalize().Z < 0.99)
                throw new InvalidOperationException("AVF Projection: поддерживаются только планы с видом сверху.");
            using (var range = plan.GetViewRange()) {
                var id = range.GetLevelId(PlanViewPlane.TopClipPlane);
                if (!(doc.GetElement(id) is Level level))
                    throw new InvalidOperationException("AVF Projection: задайте конечную верхнюю границу диапазона вида.");
                return level.ProjectElevation + range.GetOffset(PlanViewPlane.TopClipPlane) - 5.0 / 304.8;
            }
        }
        static List<Solid> ProjectionBodies(Document doc, LhPart part, double plane) {
            var bodies = new List<Solid>();
            double thickness = 10.0 / 304.8;
            foreach (var loops in LowHeightService.ProjectionFootprint(part, plane - thickness, doc.Application.ShortCurveTolerance * 1.1)) {
                try {
                    bodies.Add(GeometryCreationUtilities.CreateExtrusionGeometry(loops, XYZ.BasisZ, thickness));
                } catch (Autodesk.Revit.Exceptions.ArgumentException) { /* reported as missing contour */ }
            }
            return bodies;
        }
    }
}
