// Adapted from PBCord 42dc8238e64c42f7a545915fd37a0c8523dd1e41
using System;
using System.Collections.Generic;
using System.Linq;
using W=System.Windows;
using C=System.Windows.Controls;
using M=System.Windows.Media;
using System.Windows.Interop;

namespace WFAS.UI
{
    internal static class FluentLevelDialog
    {
        internal static HashSet<string> Pick(W.Window owner,string title,string hint,IEnumerable<(string name,double mm)> levels,HashSet<string> selected,PanePalette p)
        {
            var rows=levels.Reverse().ToList();
            var checks=new List<C.CheckBox>();
            var window=new W.Window { Title=title, Width=520, Height=560, MinWidth=380, MinHeight=320,
                ShowInTaskbar=false, WindowStartupLocation=W.WindowStartupLocation.CenterOwner,
                Background=p.Bg, Foreground=p.Text, FontFamily=new M.FontFamily("Segoe UI"), FontSize=13 };
            if(owner!=null)window.Owner=owner;
            var grid=new C.Grid { Margin=new W.Thickness(16) };
            grid.RowDefinitions.Add(new C.RowDefinition { Height=W.GridLength.Auto });
            grid.RowDefinitions.Add(new C.RowDefinition { Height=new W.GridLength(1,W.GridUnitType.Star) });
            grid.RowDefinitions.Add(new C.RowDefinition { Height=W.GridLength.Auto });
            var header=new C.StackPanel { Margin=new W.Thickness(0,0,0,12) };
            header.Children.Add(new C.TextBlock { Text=title, FontSize=19, FontWeight=W.FontWeights.SemiBold, TextWrapping=W.TextWrapping.Wrap });
            header.Children.Add(new C.TextBlock { Text=hint, TextWrapping=W.TextWrapping.Wrap, Margin=new W.Thickness(0,8,0,0) });
            grid.Children.Add(header);
            var list=new C.StackPanel();
            foreach(var row in rows)
            {
                var check=new C.CheckBox { Content=row.name+"   ("+row.mm.ToString("0")+" мм)", IsChecked=selected.Contains(row.name),
                    Foreground=p.Text, Margin=new W.Thickness(8,5,8,5), MinHeight=24 };
                checks.Add(check); list.Children.Add(check);
            }
            var scroll=new C.ScrollViewer { Content=list, VerticalScrollBarVisibility=C.ScrollBarVisibility.Auto };
            C.Grid.SetRow(scroll,1); grid.Children.Add(scroll);
            var footer=new C.WrapPanel { Margin=new W.Thickness(0,12,0,0) };
            void Add(string label,Action action) {
                var b=new PaneButton(label,p) { MinHeight=32, MinWidth=78, Margin=new W.Thickness(0,0,8,4), Focusable=true };
                b.Click+=action;
                b.KeyDown+=(s,e)=>{if(e.Key==System.Windows.Input.Key.Enter||e.Key==System.Windows.Input.Key.Space){e.Handled=true;action();}};
                footer.Children.Add(b);
            }
            Add("Все",()=>{foreach(var c in checks)c.IsChecked=true;});
            Add("Снять",()=>{foreach(var c in checks)c.IsChecked=false;});
            Add("ОК",()=>window.DialogResult=true);
            Add("Отмена",()=>window.DialogResult=false);
            C.Grid.SetRow(footer,2); grid.Children.Add(footer);
            window.Content=grid;
            window.PreviewKeyDown+=(s,e)=>{if(e.Key==System.Windows.Input.Key.Escape){e.Handled=true;window.DialogResult=false;}};
            if(window.ShowDialog()!=true)return null;
            return new HashSet<string>(rows.Where((r,i)=>checks[i].IsChecked==true).Select(r=>r.name));
        }
    }
}
