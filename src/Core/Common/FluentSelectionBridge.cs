using System;
using System.Linq;
using W = System.Windows;
using C = System.Windows.Controls;
using F = System.Windows.Forms;
using System.Windows.Interop;

namespace PBCord
{
    // Transitional adapter: retain existing typed ComboBox items and event handlers.
    internal static class FluentSelectionBridge
    {
        internal static void Attach(F.Control parent)
        {
            foreach (F.Control child in parent.Controls.Cast<F.Control>().ToArray())
            {
                if (child is F.ComboBox combo && combo.DropDownStyle == F.ComboBoxStyle.DropDownList)
                    Replace(combo);
                else if (!(child is F.DataGridView || child is F.NumericUpDown || child is F.TextBoxBase || child is F.ComboBox))
                    Attach(child);
            }
        }

        static void Replace(F.ComboBox combo)
        {
            var parent = combo.Parent;
            var button = new F.Button { Bounds=combo.Bounds, Anchor=combo.Anchor, TabIndex=combo.TabIndex,
                TextAlign=System.Drawing.ContentAlignment.MiddleLeft, AutoEllipsis=true, Enabled=combo.Enabled };
            var tips = UiTips.New();
            void Sync()
            {
                button.Text=(combo.SelectedIndex<0?"Выберите значение":combo.GetItemText(combo.SelectedItem))+"  ▾";
                tips.SetToolTip(button,combo.Text);
                button.Enabled=combo.Enabled;
            }
            combo.SelectedIndexChanged += (s,e)=>Sync();
            combo.TextChanged += (s,e)=>Sync();
            combo.EnabledChanged += (s,e)=>Sync();
            button.Click += (s,e)=>
            {
                var p=PanePalette.Make(FluentTheme.RevitDark());
                var selector=new FluentInlineSelector(p);
                selector.SetItems(combo.Items.Cast<object>().Select(x=>combo.GetItemText(x)),combo.SelectedIndex);
                var dialog=new W.Window { Title="Выбор значения", Width=620, Height=420,
                    MinWidth=320, MinHeight=220, ShowInTaskbar=false, Background=p.Bg,
                    WindowStartupLocation=W.WindowStartupLocation.CenterOwner };
                var body=new C.StackPanel { Margin=new W.Thickness(16) };
                body.Children.Add(selector);
                dialog.Content=new C.ScrollViewer { Content=body, VerticalScrollBarVisibility=C.ScrollBarVisibility.Auto };
                var owner=combo.FindForm();
                if(owner!=null) new WindowInteropHelper(dialog).Owner=owner.Handle;
                int index=combo.SelectedIndex;
                selector.SelectionConfirmed += i=>{index=i;dialog.DialogResult=true;};
                dialog.PreviewKeyDown += (o,k)=>{if(k.Key==System.Windows.Input.Key.Escape && !k.Handled) dialog.Close();};
                dialog.Loaded += (o,args)=>selector.Open();
                if(dialog.ShowDialog()==true && index>=0 && index<combo.Items.Count) combo.SelectedIndex=index;
            };
            parent.Controls.Add(button);
            combo.Visible=false;
            combo.TabStop=false;
            Sync();
        }
    }
}
