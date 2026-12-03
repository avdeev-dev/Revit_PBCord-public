using System;
using System.Linq;
using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Autodesk.Revit.UI.Selection;
using W = System.Windows;
using C = System.Windows.Controls;
using System.Windows.Interop;
namespace PBCord {
 [Transaction(TransactionMode.Manual)]
 public sealed class LowHeightEditCommand : IExternalCommand {
  sealed class Filter : ISelectionFilter {
   readonly System.Collections.Generic.HashSet<ElementId> ids;
   readonly ElementId view;
   public Filter(Document d, View v) { ids = new System.Collections.Generic.HashSet<ElementId>(LowHeightService.StoredIds(d,v)); ids.UnionWith(AbCeilingService.StoredIds(d,v)); view=v.Id; }
   public bool AllowElement(Element e) => e != null && e.OwnerViewId == view && ids.Contains(e.Id) && (e is FilledRegion || e is TextNote);
   public bool AllowReference(Reference r, XYZ p) => false;
  }
  public Result Execute(ExternalCommandData data, ref string message, ElementSet elements) {
   using var operation=CheckOperation.Gate.TryEnter();
   if(operation==null)return Result.Cancelled;
   var ui=data.Application.ActiveUIDocument; var doc=ui?.Document;
   if(doc==null || !(doc.ActiveView is ViewPlan view) || view.IsTemplate) return Result.Cancelled;
   if(!CheckContext.CanWrite(doc)){TaskDialog.Show("PBCord","Документ недоступен для изменения.");return Result.Cancelled;}
   try {
    var filter=new Filter(doc,view);
    var ids=ui.Selection.GetElementIds().Where(id=> {var e=doc.GetElement(id); return e!=null && filter.AllowElement(e);}).ToList();
    if(ids.Count==0) ids=ui.Selection.PickObjects(ObjectType.Element,filter,"Выберите заливки и подписи PBCord; нажмите Готово").Select(r=>r.ElementId).Distinct().ToList();
    if(ids.Count==0) return Result.Cancelled;
    int fills=ids.Count(id=>doc.GetElement(id) is FilledRegion);
    int notes=ids.Count(id=>doc.GetElement(id) is TextNote);
    var p=PanePalette.Make(FluentTheme.RevitDark());
    var window=new W.Window {Title="PBCord — редактирование результатов",Width=540,SizeToContent=W.SizeToContent.Height,
      MinWidth=400,ShowInTaskbar=false,ResizeMode=W.ResizeMode.NoResize,Background=p.Bg,Foreground=p.Text,
      WindowStartupLocation=W.WindowStartupLocation.CenterOwner,FontSize=13};
    new WindowInteropHelper(window).Owner=data.Application.MainWindowHandle;
    var body=new C.StackPanel {Margin=new W.Thickness(20)};
    body.Children.Add(new C.TextBlock {Text="Удалить выбранное оформление?",FontSize=20,FontWeight=W.FontWeights.SemiBold,TextWrapping=W.TextWrapping.Wrap});
    body.Children.Add(new C.TextBlock {Text="Заливки: "+fills+"    Подписи: "+notes,Margin=new W.Thickness(0,16,0,12),FontSize=16});
    body.Children.Add(new C.TextBlock {Text="Повторный расчёт не выполняется. Исходные элементы и остальные результаты не изменяются. Отменить удаление можно в Revit. При новой проверке оформление может появиться снова.",TextWrapping=W.TextWrapping.Wrap});
    var footer=new C.WrapPanel {HorizontalAlignment=W.HorizontalAlignment.Right,Margin=new W.Thickness(0,20,0,0)};
    void Add(string label,bool accept) {
      var button=new PaneButton(label,p){MinWidth=112,MinHeight=34,Focusable=true,Margin=new W.Thickness(8,0,0,0)};
      button.Click+=()=>window.DialogResult=accept;
      button.KeyDown+=(o,k)=>{if(k.Key==System.Windows.Input.Key.Enter||k.Key==System.Windows.Input.Key.Space){k.Handled=true;window.DialogResult=accept;}};
      footer.Children.Add(button);
      if(!accept)window.Loaded+=(o,e)=>button.Focus();
    }
    Add("Отмена",false); Add("Удалить",true);
    body.Children.Add(footer); window.Content=body;
    window.PreviewKeyDown+=(o,k)=>{if(k.Key==System.Windows.Input.Key.Escape){k.Handled=true;window.DialogResult=false;}};
    bool confirmed;
    try { confirmed=window.ShowDialog()==true; }
    finally { window.Content=null; }
    if(!confirmed)return Result.Cancelled;
    if(!CheckContext.IsCurrent(data.Application,doc,view)||!CheckContext.CanWrite(doc)) {
     TaskDialog.Show("PBCord","Документ или вид изменился либо недоступен для изменения. Повторите выбор.");
     return Result.Cancelled;
    }
    var currentFilter=new Filter(doc,view);
    if(ids.Any(id=>!currentFilter.AllowElement(doc.GetElement(id)))) {
     TaskDialog.Show("PBCord","Выбранные результаты изменились. Повторите выбор.");
     return Result.Cancelled;
    }
    using(var t=new Transaction(doc,"PBCord — удалить выбранное оформление")) {
     if(t.Start()!=TransactionStatus.Started) return Result.Failed;
     var removed=doc.Delete(ids);
     if(removed.Any(id=>!ids.Contains(id))) {t.RollBack(); TaskDialog.Show("PBCord","Удаление затрагивает дополнительные элементы. Операция отменена.");return Result.Cancelled;}
     if(t.Commit()!=TransactionStatus.Committed) return Result.Failed;
    }
    return Result.Succeeded;
   } catch(Autodesk.Revit.Exceptions.OperationCanceledException) {return Result.Cancelled;} catch(Exception ex) {message=ex.Message;return Result.Failed;}
  }
 }
}
