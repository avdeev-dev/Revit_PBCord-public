// Adapted from PBCord 42dc8238e64c42f7a545915fd37a0c8523dd1e41
using System;
using System.Drawing;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
namespace WFAS.UI
{
    internal static class FluentColorDialog
    {
        internal static Color? Pick(Color initial,Window owner,PanePalette p)
        {
            var w=new Window{Title="Выбор цвета",Width=400,Height=340,MinWidth=320,MinHeight=300,Background=p.Bg,Foreground=p.Text,ShowInTaskbar=false,WindowStartupLocation=WindowStartupLocation.CenterOwner};
            if(owner!=null)w.Owner=owner;
            var panel=new StackPanel{Margin=new Thickness(16)};
            var preview=new Border{Height=50,CornerRadius=new CornerRadius(6),Margin=new Thickness(0,0,0,12)};
            panel.Children.Add(preview);
            var values=new[]{(double)initial.R,(double)initial.G,(double)initial.B};
            var names=new[]{"Красный","Зелёный","Синий"};
            Color Current()=>Color.FromArgb((int)values[0],(int)values[1],(int)values[2]);
            void Paint(){preview.Background=PanePalette.BrushOf(Current());}
            for(int i=0;i<3;i++)
            {
                int n=i;var label=new TextBlock{Text=names[n]+" — "+values[n]};
                var slider=new Slider{Minimum=0,Maximum=255,Value=values[n],TickFrequency=1,IsSnapToTickEnabled=true,Margin=new Thickness(0,4,0,10)};
                slider.ValueChanged+=(s,e)=>{values[n]=e.NewValue;label.Text=names[n]+" — "+values[n];Paint();};
                panel.Children.Add(label);panel.Children.Add(slider);
            }
            var footer=new WrapPanel();
            var ok=new Button{Content="ОК",MinWidth=90,Margin=new Thickness(0,0,8,0),IsDefault=true};
            var cancel=new Button{Content="Отмена",MinWidth=90,IsCancel=true};
            ok.Click+=(s,e)=>w.DialogResult=true;footer.Children.Add(ok);footer.Children.Add(cancel);panel.Children.Add(footer);
            w.Content=panel;Paint();return w.ShowDialog()==true?Current():(Color?)null;
        }
    }
}
