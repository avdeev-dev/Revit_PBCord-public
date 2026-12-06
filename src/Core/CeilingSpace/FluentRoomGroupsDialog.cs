using System;
using System.Collections.Generic;
using System.Linq;
using W=System.Windows;
using C=System.Windows.Controls;

namespace PBCord
{
    internal static class FluentRoomGroupsDialog
    {
        internal static HashSet<string> Pick(W.Window owner,IEnumerable<(string name,int count)> groups,HashSet<string> selected)
        {
            var rows=groups.ToList();
            var palette=WFAS.UI.PanePalette.Make(FluentTheme.RevitDark());
            var window=new W.Window {Title="Группы помещений по имени",Owner=owner,Width=540,Height=560,MinWidth=380,MinHeight=320,
                ShowInTaskbar=false,WindowStartupLocation=W.WindowStartupLocation.CenterOwner,Background=palette.Bg,Foreground=palette.Text,
                FontFamily=new W.Media.FontFamily("Segoe UI"),FontSize=13,UseLayoutRounding=true};
            using var cleanup=new DialogCleanup();
            cleanup.Add(()=>window.Content=null);
            var grid=new C.Grid{Margin=new W.Thickness(16)};
            grid.RowDefinitions.Add(new C.RowDefinition{Height=W.GridLength.Auto});
            grid.RowDefinitions.Add(new C.RowDefinition{Height=new W.GridLength(1,W.GridUnitType.Star)});
            grid.RowDefinitions.Add(new C.RowDefinition{Height=W.GridLength.Auto});
            grid.Children.Add(new C.TextBlock {Text="Одна строка — все помещения с одинаковым параметром «Имя». Выберите группы целиком.",TextWrapping=W.TextWrapping.Wrap,Margin=new W.Thickness(0,0,0,12)});
            var list=new C.StackPanel();
            var checks=rows.Select(r=>new C.CheckBox{Content=new C.TextBlock{Text=$"{r.name} ({r.count})",TextWrapping=W.TextWrapping.Wrap},
                IsChecked=selected.Contains(r.name),Foreground=palette.Text,Margin=new W.Thickness(4,5,4,5)}).ToList();
            foreach(var check in checks)list.Children.Add(check);
            var scroll=new C.ScrollViewer{Content=list,VerticalScrollBarVisibility=C.ScrollBarVisibility.Auto};
            C.Grid.SetRow(scroll,1);grid.Children.Add(scroll);
            var footer=new C.WrapPanel{Margin=new W.Thickness(0,12,0,0)};
            void Add(string label,Action action,bool primary=false)
            {
                var button=new WFAS.UI.PaneButton(label,palette){MinHeight=32,MinWidth=80,Margin=new W.Thickness(0,0,8,4),Focusable=true,Active=primary};
                System.Windows.Input.KeyEventHandler key=(s,e)=>{if(e.Key==System.Windows.Input.Key.Enter||e.Key==System.Windows.Input.Key.Space){e.Handled=true;action();}};
                button.Click+=action;button.KeyDown+=key;cleanup.Add(()=>button.Click-=action);cleanup.Add(()=>button.KeyDown-=key);footer.Children.Add(button);
            }
            Add("Все",()=>{foreach(var c in checks)c.IsChecked=true;});
            Add("Снять",()=>{foreach(var c in checks)c.IsChecked=false;});
            Add("Отмена",()=>window.DialogResult=false);
            Add("ОК",()=>{if(checks.Any(c=>c.IsChecked==true))window.DialogResult=true;else W.MessageBox.Show(window,"Выберите хотя бы одну группу.","PBCord");},true);
            System.Windows.Input.KeyEventHandler escape=(s,e)=>{if(e.Key==System.Windows.Input.Key.Escape){e.Handled=true;window.DialogResult=false;}};
            window.PreviewKeyDown+=escape;cleanup.Add(()=>window.PreviewKeyDown-=escape);
            C.Grid.SetRow(footer,2);grid.Children.Add(footer);window.Content=grid;
            return window.ShowDialog()==true?new HashSet<string>(rows.Where((r,i)=>checks[i].IsChecked==true).Select(r=>r.name),StringComparer.OrdinalIgnoreCase):null;
        }
    }
}
