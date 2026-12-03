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
    [Transaction(TransactionMode.Manual)]
    public class LowHeightCommand : IExternalCommand
    {
        const string Title = "Отображение занижения высот";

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
            using var diagnostics = new WFAS.Diagnostics.RunDiagnostics("PBCord", "low_height");
            try
            {
                LowHeightForm f;
                using (f = new LowHeightForm(doc))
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

                // область проверки — рамкой на плане
                if (f.Options.AreaMode)
                {
                    try
                    {
                        var box = uidoc.Selection.PickBox(PickBoxStyle.Enclosing, "Занижение высот: выделите рамкой область проверки на плане");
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
                bool projection = f.UseProjection;
                bool surface = f.UseSurface || projection;
                bool avf = f.UseAvf || surface;
                var log = new List<string>();
                var zones = new List<LhZone>();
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
                        var current = LowHeightService.Analyze(doc, selected, f.Options, f.Sources, f.Target, log, progress, f.Target2, diagnostics);
                        diagnostics.Metric("analysis_ms", timer.ElapsedMilliseconds);
                        timer.Restart();
                        operation.Token.ThrowIfCancellationRequested();
                        var file = LocalExclusions.FileFor(doc, selected);
                        var exclusions = LocalExclusions.Load(file);
                        current = LocalExclusions.Filter(current, exclusions, log);
                        if (surface) {
                            log.Add(AvfSurface.Draw(doc, selected, current.SelectMany(z => z.Parts), projection));
                            if (current.Any(z => z.Hit) || f.Options.DeleteOld)
                                LowHeightService.Draw(doc, selected, current, f.Options, f.Sources, LowHeightService.Levels(doc, f.LevelsSource, f.Options.LevelNames), log, labelsOnly: true);
                        }
                        else if (avf) log.Add(AvfPreview.Draw(doc, selected, current.SelectMany(z => z.Parts).Select(p => p.Point)));
                        else if (current.Any(z => z.Hit) || f.Options.DeleteOld)
                            LowHeightService.Draw(doc, selected, current, f.Options, f.Sources, LowHeightService.Levels(doc, f.LevelsSource, f.Options.LevelNames), log);
                        diagnostics.Metric("results_ms", timer.ElapsedMilliseconds);
                        diagnostics.Metric("view_targets", current.Count);
                        diagnostics.Metric("view_hits", current.Count(z => z.Hit));
                        zones.AddRange(current);
                    }
                    }, operation.Token);
                }
                catch (OperationCanceledException) { diagnostics.Finish("cancelled"); TaskDialog.Show(Title, "Проверка отменена."); return Result.Cancelled; }

                diagnostics.Memory();
                diagnostics.Metric("targets", zones.Count);
                diagnostics.Metric("hits", zones.Count(z => z.Hit));
                diagnostics.Finish("committed");
                if (avf) uidoc.RefreshActiveView();
                var byModel = zones.SelectMany(z => z.Models).GroupBy(m => m).OrderBy(g => g.Key, NaturalComparer.Instance)
                    .Select(g => $"{g.Key}: зон {g.Count()}");
                var td = new TaskDialog(Title)
                {
                    MainInstruction = $"Зон с занижением: {zones.Count(z => z.Hit)} из {zones.Count}",
                    MainContent = string.Join("\n", log) + (zones.Any(z => z.Hit) ? "\n\n" + string.Join("\n", byModel) : ""),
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
