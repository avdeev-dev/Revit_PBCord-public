using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Autodesk.Revit.UI.Selection;
using TaskDialog = Autodesk.Revit.UI.TaskDialog;

namespace PBCord
{
    /// <summary>Потолки и запотолочное пространство: что не спрятать под потолком и что проходит над ним слишком близко.</summary>
    [Transaction(TransactionMode.Manual)]
    public class AbCeilingCommand : IExternalCommand
    {
        const string Title = "Потолки и запотолочное пространство";

        public Result Execute(ExternalCommandData data, ref string message, ElementSet elements)
        {
            using var operation = CheckOperation.Gate.TryEnter();
            if (operation == null) return Result.Cancelled;
            UIDocument uidoc = data.Application.ActiveUIDocument;
            Document doc = uidoc?.Document;
            if (doc == null) return Result.Cancelled;
            if (!(doc.ActiveView is ViewPlan view) || view.IsTemplate)
            {
                TaskDialog.Show(Title, "Откройте план этажа и запустите команду снова.");
                return Result.Cancelled;
            }
            if (!CheckContext.CanWrite(doc))
            {
                TaskDialog.Show(Title, "Документ недоступен для изменения.");
                return Result.Cancelled;
            }
            var owner = new WindowWrapper(data.Application.MainWindowHandle);
            using var diagnostics = new WFAS.Diagnostics.RunDiagnostics("PBCord", "ceiling_space");
            try
            {
                AbCeilingForm f;
                using (f = new AbCeilingForm(doc))
                {
                    var answer=f.ShowDialog(owner);
                    f.RecordMetadata(diagnostics);
                    if (answer != DialogResult.OK) { diagnostics.Finish("cancelled_settings"); return Result.Cancelled; }
                }

                if (!CheckContext.IsCurrent(data.Application, doc, view))
                {
                    diagnostics.Finish("context_changed");
                    TaskDialog.Show(Title, "Активный документ или вид изменился. Запустите проверку повторно.");
                    return Result.Cancelled;
                }

                if (f.Options.AreaMode)
                {
                    try
                    {
                        var box = uidoc.Selection.PickBox(PickBoxStyle.Enclosing, "Запотолочное пространство: выделите рамкой область проверки на плане");
                        f.Options.Area = new Box
                        {
                            MinX = Math.Min(box.Min.X, box.Max.X), MaxX = Math.Max(box.Min.X, box.Max.X),
                            MinY = Math.Min(box.Min.Y, box.Max.Y), MaxY = Math.Max(box.Min.Y, box.Max.Y),
                            MinZ = double.MinValue, MaxZ = double.MaxValue
                        };
                    }
                    catch (Autodesk.Revit.Exceptions.OperationCanceledException) { diagnostics.Finish("cancelled_selection"); return Result.Cancelled; }
                }

                var selectedViews = f.Options.AreaMode ? new List<ViewPlan> { view } : BatchViews.Pick(doc, view, owner);
                if (selectedViews.Count == 0) { diagnostics.Finish("cancelled_views"); return Result.Cancelled; }
                if (!CheckContext.IsCurrent(data.Application, doc, view) ||
                    selectedViews.Any(v => !CheckContext.IsUsableView(doc, v)))
                {
                    diagnostics.Finish("context_changed");
                    TaskDialog.Show(Title, "Документ или выбранные виды изменились. Запустите проверку повторно.");
                    return Result.Cancelled;
                }
                if (!CheckContext.CanWrite(doc))
                {
                    diagnostics.Finish("document_not_writable");
                    TaskDialog.Show(Title, "Документ недоступен для изменения.");
                    return Result.Cancelled;
                }
                diagnostics.Metric("views", selectedViews.Count);
                diagnostics.Memory();
                bool avf = f.UseAvf;
                var log = new List<string>();
                var ceils = new List<AbCeil>();
                try
                {
                    using var progress = new CheckProgress(operation, selectedViews.Count);
                    int viewIndex = 0;
                    WFAS.Revit.TransactionBatch.Run(doc, "PBCord — пакетная проверка", () =>
                    {
                    foreach (var selected in selectedViews)
                    {
                        operation.Token.ThrowIfCancellationRequested();
                        if (!CheckContext.IsUsableView(doc, selected))
                            throw new InvalidOperationException("Выбранный вид больше недоступен.");
                        progress.BeginView(++viewIndex, selected.Name);
                        log.Add("Вид: " + selected.Name);
                        var timer = System.Diagnostics.Stopwatch.StartNew();
                        var current = AbCeilingService.Analyze(doc, selected, f.Options, f.Sources, f.CeilSource, log, progress, diagnostics);
                        diagnostics.Metric("analysis_ms", timer.ElapsedMilliseconds);
                        timer.Restart();
                        operation.Token.ThrowIfCancellationRequested();
                        if (!CeilingFootprintRules.ShouldReplaceResults(current.Count))
                        {
                            diagnostics.Metric("view_targets", 0);
                            diagnostics.Metric("view_hits", 0);
                            if (CeilingFootprintRules.ShouldClearOldResults(f.Options.DeleteOld, f.Options.UseRoomFilter))
                            {
                                int removed = AbCeilingService.ClearOld(doc, selected, f.Options.Area);
                                diagnostics.Metric("view_results_cleared_no_targets", removed);
                                log.Add($"Потолки не найдены — прежние результаты очищены ({removed} элементов).");
                            }
                            else
                            {
                                diagnostics.Metric("view_results_preserved_no_targets", 1);
                                log.Add("Потолки не найдены — существующие результаты сохранены настройками удаления или режимом помещений.");
                            }
                            diagnostics.Metric("results_ms", timer.ElapsedMilliseconds);
                            continue;
                        }
                        var labels = AbCeilingService.MakeLabels(doc, current, f.Options, log, f.Sources, progress);
                        if (avf) log.Add(AvfPreview.Draw(doc, selected, current.SelectMany(z => z.Parts).Select(p => p.Point)));
                        else if (labels.Count > 0 || (f.Options.DeleteOld && !f.Options.UseRoomFilter))
                            AbCeilingService.Draw(doc, selected, current, labels, f.Options, f.Sources, log);
                        diagnostics.Metric("results_ms", timer.ElapsedMilliseconds);
                        diagnostics.Metric("view_targets", current.Count);
                        diagnostics.Metric("view_hits", current.Count(z => z.Hit));
                        ceils.AddRange(current);
                    }
                    }, operation.Token);
                }
                catch (OperationCanceledException) { diagnostics.Finish("cancelled"); TaskDialog.Show(Title, "Проверка отменена."); return Result.Cancelled; }

                diagnostics.Memory();
                diagnostics.Metric("targets", ceils.Count);
                diagnostics.Metric("hits", ceils.Count(z => z.Hit));
                diagnostics.Finish(ceils.Count == 0 ? "no_ceiling_targets" : "committed");
                if (avf && ceils.Count > 0) uidoc.RefreshActiveView();
                var byModel = ceils.SelectMany(z => z.Models).GroupBy(m => m).OrderBy(g => g.Key, NaturalComparer.Instance)
                    .Select(g => $"{g.Key}: участков {g.Count()}");
                var td = new TaskDialog(Title)
                {
                    MainInstruction = ceils.Count == 0
                        ? (CeilingFootprintRules.ShouldClearOldResults(f.Options.DeleteOld, f.Options.UseRoomFilter)
                            ? "Потолки не найдены — прежние результаты очищены"
                            : "Потолки не найдены — существующие результаты сохранены")
                        : $"Потолков с элементами: {ceils.Count(c => c.Hit)} из {ceils.Count}",
                    MainContent = string.Join("\n", log) + (byModel.Any() ? "\n\n" + string.Join("\n", byModel) : ""),
                    CommonButtons = TaskDialogCommonButtons.Close
                };
                td.AddCommandLink(TaskDialogCommandLinkId.CommandLink1, "Открыть папку диагностики");
                if(td.Show()==TaskDialogResult.CommandLink1)
                {
                    try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(WFAS.Diagnostics.RunDiagnostics.DirectoryFor("PBCord")) { UseShellExecute=true }); }
                    catch(Exception) { TaskDialog.Show(Title,"Папка диагностики недоступна."); }
                }
                return Result.Succeeded;
            }
            catch (Exception ex)
            {
                diagnostics.Metric("error_hresult", ex.HResult);
                diagnostics.Finish("failed");
                message = ex.Message;
                TaskDialog.Show(Title + " — ошибка", ex.ToString());
                return Result.Failed;
            }
        }
    }
}
