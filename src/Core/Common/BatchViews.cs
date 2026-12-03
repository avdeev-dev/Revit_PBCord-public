using System;
using System.Linq;
using System.Collections.Generic;
using Autodesk.Revit.DB;
using W=System.Windows;
using C=System.Windows.Controls;
using D=System.Windows.Data;
using F=System.Windows.Forms;
using System.Windows.Interop;

namespace PBCord
{
    internal static class BatchViews
    {
        internal static List<ViewPlan> Pick(Document doc,ViewPlan active,F.IWin32Window owner)
        {
            var views = new FilteredElementCollector(doc).OfClass(typeof(ViewPlan)).Cast<ViewPlan>()
                .Where(v=>!v.IsTemplate && v.GenLevel!=null && (v.ViewType==ViewType.FloorPlan || v.ViewType==ViewType.CeilingPlan || v.ViewType==ViewType.EngineeringPlan))
                .OrderBy(v=>v.GenLevel.ProjectElevation).ThenBy(v=>v.Name).ToList();
            var rows=views.Select((v,i)=>new BatchViewChoice(i,v.GenLevel.Name+" | "+v.Name,v.Id==active.Id)).ToList();
            var p=WFAS.UI.PanePalette.Make(FluentTheme.RevitDark());
            var window=new W.Window
            {
                Title="PBCord — выбор видов",Width=680,Height=560,MinWidth=440,MinHeight=360,
                ShowInTaskbar=false,WindowStartupLocation=W.WindowStartupLocation.CenterOwner,
                Background=p.Bg,Foreground=p.Text,FontFamily=new W.Media.FontFamily("Segoe UI"),FontSize=13,
                UseLayoutRounding=true
            };
            using var cleanup=new DialogCleanup();
            cleanup.Add(()=>window.Content=null);
            if(owner!=null)new WindowInteropHelper(window).Owner=owner.Handle;
            var grid=new C.Grid{Margin=new W.Thickness(16)};
            grid.RowDefinitions.Add(new C.RowDefinition{Height=W.GridLength.Auto});
            grid.RowDefinitions.Add(new C.RowDefinition{Height=new W.GridLength(1,W.GridUnitType.Star)});
            grid.RowDefinitions.Add(new C.RowDefinition{Height=W.GridLength.Auto});
            var head=new C.StackPanel{Margin=new W.Thickness(0,0,0,12)};
            head.Children.Add(new C.TextBlock{Text="Выберите планы для проверки",FontSize=20,FontWeight=W.FontWeights.SemiBold,TextWrapping=W.TextWrapping.Wrap});
            head.Children.Add(new C.TextBlock{Text="Поиск по уровню или названию вида. Отмеченные виды сохраняются при изменении поиска.",Foreground=p.Text2,TextWrapping=W.TextWrapping.Wrap,Margin=new W.Thickness(0,6,0,8)});
            var search=new C.TextBox{Background=p.Ctl,Foreground=p.Text,BorderBrush=p.Border,CaretBrush=p.Text,MinHeight=30,Padding=new W.Thickness(8,4,8,4),ToolTip="Поиск по уровню или виду"};
            W.Automation.AutomationProperties.SetName(search,"Поиск по уровню или виду");
            head.Children.Add(search);
            grid.Children.Add(head);
            var view=D.CollectionViewSource.GetDefaultView(rows);
            view.Filter=o=>o is BatchViewChoice row && row.Matches(search.Text);
            cleanup.Add(()=>view.Filter=null);
            C.TextChangedEventHandler onSearch=(s,e)=>view.Refresh();
            search.TextChanged+=onSearch;
            cleanup.Add(()=>search.TextChanged-=onSearch);
            var list=new C.ListBox{Background=p.Card,Foreground=p.Text,BorderBrush=p.Border,BorderThickness=new W.Thickness(1),ItemsSource=view};
            cleanup.Add(()=>list.ItemsSource=null);
            C.ScrollViewer.SetCanContentScroll(list,true);
            C.ScrollViewer.SetHorizontalScrollBarVisibility(list,C.ScrollBarVisibility.Disabled);
            C.VirtualizingPanel.SetIsVirtualizing(list,true);
            C.VirtualizingPanel.SetVirtualizationMode(list,C.VirtualizationMode.Recycling);
            var style=new W.Style(typeof(C.ListBoxItem));
            style.Setters.Add(new W.Setter(C.Control.HorizontalContentAlignmentProperty,W.HorizontalAlignment.Stretch));
            list.ItemContainerStyle=style;
            var check=new W.FrameworkElementFactory(typeof(C.CheckBox));
            check.SetValue(C.Control.ForegroundProperty,p.Text);
            check.SetValue(W.FrameworkElement.MarginProperty,new W.Thickness(6,5,6,5));
            check.SetBinding(C.Primitives.ToggleButton.IsCheckedProperty,new D.Binding(nameof(BatchViewChoice.Selected)){Mode=D.BindingMode.TwoWay,UpdateSourceTrigger=D.UpdateSourceTrigger.PropertyChanged});
            var text=new W.FrameworkElementFactory(typeof(C.TextBlock));
            text.SetValue(C.TextBlock.TextWrappingProperty,W.TextWrapping.Wrap);
            text.SetBinding(C.TextBlock.TextProperty,new D.Binding(nameof(BatchViewChoice.Label)));
            check.AppendChild(text);
            list.ItemTemplate=new W.DataTemplate{VisualTree=check};
            C.Grid.SetRow(list,1);grid.Children.Add(list);
            var footer=new C.WrapPanel{Margin=new W.Thickness(0,12,0,0),HorizontalAlignment=W.HorizontalAlignment.Right};
            var count=new C.TextBlock{Foreground=p.Text2,VerticalAlignment=W.VerticalAlignment.Center,Margin=new W.Thickness(0,0,12,4)};
            var cancel=new WFAS.UI.PaneButton("Отмена",p){Focusable=true,MinWidth=100,MinHeight=34};
            var ok=new WFAS.UI.PaneButton("Проверить",p){Focusable=true,MinWidth=120,MinHeight=34,Active=true};
            int selected=rows.Count(r=>r.Selected);
            void UpdateCount(){count.Text="Выбрано: "+selected+" из "+rows.Count;ok.IsEnabled=selected>0;}
            System.ComponentModel.PropertyChangedEventHandler changed=(s,e)=>{
                if(e.PropertyName==nameof(BatchViewChoice.Selected)&&s is BatchViewChoice row){selected+=row.Selected?1:-1;UpdateCount();}
            };
            foreach(var row in rows){row.PropertyChanged+=changed;cleanup.Add(()=>row.PropertyChanged-=changed);}
            void BindButton(WFAS.UI.PaneButton button,Action action)
            {
                Action invoke=()=>{if(button.IsEnabled)action();};
                System.Windows.Input.KeyEventHandler key=(s,e)=>{
                    if(e.Key==System.Windows.Input.Key.Enter||e.Key==System.Windows.Input.Key.Space){e.Handled=true;invoke();}
                };
                button.Click+=invoke;button.KeyDown+=key;
                cleanup.Add(()=>button.Click-=invoke);
                cleanup.Add(()=>button.KeyDown-=key);
            }
            BindButton(cancel,()=>window.DialogResult=false);
            BindButton(ok,()=>{if(selected>0)window.DialogResult=true;});
            System.Windows.Input.KeyEventHandler escape=(s,e)=>{
                if(e.Key==System.Windows.Input.Key.Escape){e.Handled=true;window.DialogResult=false;}
            };
            window.PreviewKeyDown+=escape;cleanup.Add(()=>window.PreviewKeyDown-=escape);
            UpdateCount();
            footer.Children.Add(count);footer.Children.Add(cancel);footer.Children.Add(ok);
            C.Grid.SetRow(footer,2);grid.Children.Add(footer);
            window.Content=grid;
            return window.ShowDialog()==true
                ? rows.Where(r=>r.Selected).Select(r=>views[r.Index]).ToList()
                : new List<ViewPlan>();
        }
    }
}
