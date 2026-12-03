// Adapted from PBCord 42dc8238e64c42f7a545915fd37a0c8523dd1e41
using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using D=System.Drawing;

namespace WFAS.UI
{
    internal sealed class FluentModelRow
    {
        internal string Name;
        internal Func<bool> GetUse;
        internal Action<bool> SetUse;
        internal Func<string> GetGroup;
        internal Action<string> SetGroup;
        internal Func<D.Color> GetColor;
        internal Action<D.Color> SetColor;
    }
    internal sealed class FluentModelView : StackPanel
    {
        internal FluentModelView(IEnumerable<FluentModelRow> models,PanePalette p)
        {
            foreach(var model in models)
            {
                var row=new Grid{Margin=new Thickness(0,3,0,5)};
                foreach(double w in new[]{2.0,1.0,0.65})row.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(w,GridUnitType.Star)});
                var check=new CheckBox{Content=new TextBlock{Text=model.Name,TextWrapping=TextWrapping.Wrap},IsChecked=model.GetUse(),Foreground=p.Text,VerticalAlignment=VerticalAlignment.Center};
                check.Checked+=(s,e)=>model.SetUse(true);check.Unchecked+=(s,e)=>model.SetUse(false);
                var name=new TextBox{Text=model.GetGroup()??"",ToolTip="Подпись (раздел)",Background=p.Ctl,Foreground=p.Text,BorderBrush=p.Border,CaretBrush=p.Text,Padding=new Thickness(7,4,7,4),Margin=new Thickness(6,0,6,0)};
                name.TextChanged+=(s,e)=>model.SetGroup(name.Text);
                var color=new PaneButton("Цвет",p){Focusable=true};
                void Paint(){var c=model.GetColor();color.Text=c.R+","+c.G+","+c.B; color.Background=PanePalette.BrushOf(c);if(color.Child is TextBlock t)t.Foreground=PanePalette.BrushOf(c.R*299+c.G*587+c.B*114>140000?D.Color.Black:D.Color.White);}
                void Pick(){var chosen=FluentColorDialog.Pick(model.GetColor(),Window.GetWindow(this),p);if(chosen.HasValue){model.SetColor(chosen.Value);Paint();}}
                color.Click+=Pick;color.KeyDown+=(s,e)=>{if(e.Key==Key.Enter||e.Key==Key.Space){e.Handled=true;Pick();}};
                color.MouseEnter+=(s,e)=>Paint();color.MouseLeave+=(s,e)=>Paint();Paint();
                Grid.SetColumn(name,1);Grid.SetColumn(color,2);row.Children.Add(check);row.Children.Add(name);row.Children.Add(color);Children.Add(row);
            }
        }
    }
}
