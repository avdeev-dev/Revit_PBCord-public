using System;
using System.Collections.Generic;
using System.Linq;
using Autodesk.Revit.DB;
using Autodesk.Revit.DB.Analysis;
using Autodesk.Revit.UI;

namespace PBCord {
    // Experimental point-based AVF. Reuse only managers with exclusively recognized PBCord schemas.
    internal static class AvfPreview {
        internal static string Draw(Document doc, View view, IEnumerable<XYZ> points) {
            var raw = points.Where(p => p != null).ToList();
            // One representative per 300 mm cell in the plan; retain lowest point.
            double cell = 300.0 / 304.8;
            var pts = raw.GroupBy(p => (Math.Floor(p.X / cell), Math.Floor(p.Y / cell)))
                .Select(g => g.OrderBy(p => p.Z).First()).ToList();
            var manager = SpatialFieldManager.GetSpatialFieldManager(view);
            bool reused = manager != null;
            if (reused) {
                var ids = manager.GetRegisteredResults().ToList();
                if (ids.Count == 0 || ids.Any(i => {
                    using (var schema = manager.GetResultSchema(i))
                        return !AvfSurface.Owns(schema);
                })) return "AVF: чужой или неопознанный менеджер; результаты сохранены, графика PBCord не обновлена.";
            }
            if (pts.Count == 0 && !reused) return "AVF: 0 точек; графика не создана.";
            if (pts.Count > 20000) throw new InvalidOperationException("AVF: более 20000 точек; уменьшите область проверки.");
            using (var t = new Transaction(doc, "PBCord — AVF")) {
                if (t.Start() != TransactionStatus.Started) throw new InvalidOperationException("AVF: транзакция не начата.");
                const string styleName = "PBCord AVF — точки нарушений v2";
                var style = new FilteredElementCollector(doc).OfClass(typeof(AnalysisDisplayStyle))
                    .Cast<AnalysisDisplayStyle>().FirstOrDefault(x => x.Name == styleName);
                if (style == null) {
                    using (var markers = new AnalysisDisplayMarkersAndTextSettings())
                    using (var colors = new AnalysisDisplayColorSettings())
                    using (var legend = new AnalysisDisplayLegendSettings()) {
                        markers.MarkerSize = 0.015;
                        markers.MarkerType = AnalysisDisplayStyleMarkerType.Triangle;
                        colors.MinColor = new Color(255, 40, 40);
                        colors.MaxColor = new Color(255, 40, 40);
                        legend.ShowLegend = false;
                        style = AnalysisDisplayStyle.CreateAnalysisDisplayStyle(doc, styleName, markers, colors, legend);
                    }
                }
                if (reused) manager.Clear();
                else manager = SpatialFieldManager.CreateSpatialFieldManager(view, 1);
                if (pts.Count > 0) {
                    using (var schema = new AnalysisResultSchema("PBCord violation", "1 = detected violation; point preview")) {
                        schema.AnalysisDisplayStyleId = style.Id;
                        var existing = manager.GetRegisteredResults().ToList();
                        int result = -1;
                        foreach (int id in existing) {
                            using (var old = manager.GetResultSchema(id))
                                if (old.Name == schema.Name && old.Description == schema.Description) { result = id; break; }
                        }
                        if (result < 0) result = manager.RegisterResult(schema);
                        else manager.SetResultSchema(result, schema);
                        for (int start = 0; start < pts.Count; start += 500) {
                            var chunk = pts.Skip(start).Take(500).ToList();
                            int primitive = manager.AddSpatialFieldPrimitive();
                            var values = chunk.Select(p => new ValueAtPoint(new List<double> { 1.0 })).ToList();
                            manager.UpdateSpatialFieldPrimitive(primitive, new FieldDomainPointsByXYZ(chunk), new FieldValues(values), result);
                        }
                    }
                } else {
                    // Preserve the ownership signature for the next run.
                    if (!manager.GetRegisteredResults().Any())
                        using (var schema = new AnalysisResultSchema("PBCord violation", "1 = detected violation; point preview"))
                            manager.RegisterResult(schema);
                }
                if (t.Commit() != TransactionStatus.Committed) throw new InvalidOperationException("AVF: результат не зафиксирован.");
            }
            return $"AVF: исходных точек {raw.Count}, отображено {pts.Count}; " +
                (reused ? "предыдущая графика PBCord обновлена. " : "новый менеджер. ") +
                $"Режим вида: {view.DisplayStyle}. Для теста используйте «Скрытые линии». Видимость графики не подтверждена.";
        }
    }
}
