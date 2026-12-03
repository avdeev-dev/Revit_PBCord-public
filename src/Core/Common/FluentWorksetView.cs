using System;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;

namespace PBCord
{
    internal sealed class FluentWorksetView : StackPanel
    {
        readonly WorksetSelectionState state;
        readonly PanePalette palette;
        readonly List<Action> refresh=new List<Action>();
        bool syncing;
        internal FluentWorksetView(WorksetSelectionState state,PanePalette palette)
        {
            this.state=state;this.palette=palette;
            Rebuild();
        }
        internal void Rebuild()
        {
            Children.Clear();refresh.Clear();
            foreach(var model in state.Models)
            {
                var header=new CheckBox{IsThreeState=true,Foreground=palette.Text,Padding=new Thickness(4)};
                var expander=new Expander{Header=header,Foreground=palette.Text,Margin=new Thickness(0,2,0,4)};
                var list=new StackPanel{Margin=new Thickness(20,4,0,4)};
                foreach(var item in model.Items)
                {
                    var check=new CheckBox{Content=new TextBlock{Text=item.Name,TextWrapping=TextWrapping.Wrap},Foreground=palette.Text,Margin=new Thickness(0,3,0,3)};
                    check.Checked+=(s,e)=>{if(!syncing){item.Included=true;Refresh();}};
                    check.Unchecked+=(s,e)=>{if(!syncing){item.Included=false;Refresh();}};
                    refresh.Add(()=>check.IsChecked=item.Included);
                    list.Children.Add(check);
                }
                header.Click+=(s,e)=>{if(!syncing){model.SetAll(model.Included!=true);Refresh();}};
                refresh.Add(()=>{header.IsChecked=model.Included;header.Content=new TextBlock{Text=model.Name+" ("+model.Items.Count(x=>x.Included)+"/"+model.Items.Count+")",TextWrapping=TextWrapping.Wrap};});
                expander.Content=list;Children.Add(expander);
            }
            Refresh();
        }
        internal void Refresh()
        {
            syncing=true;
            try{foreach(var action in refresh)action();}
            finally{syncing=false;}
        }
    }
}
