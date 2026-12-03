// Adapted from PBCord 42dc8238e64c42f7a545915fd37a0c8523dd1e41
using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace WFAS.UI
{
    // Inline selector inspired by TkPaneView (WFAS_Tools Alpha f8dc866).
    // No Popup or native ComboBox template; selection is an index, not display text.
    internal sealed class FluentInlineSelector : StackPanel
    {
        readonly PaneButton header;
        readonly StackPanel choices;
        readonly PanePalette palette;
        readonly List<PaneButton> buttons = new List<PaneButton>();
        readonly List<string> items = new List<string>();
        int selected = -1;
        public event Action<int> SelectionChanged;
        public event Action<int> SelectionConfirmed;
        public void Open() { if (choices.Visibility != Visibility.Visible) Toggle(); }
        public int SelectedIndex => selected;

        public FluentInlineSelector(PanePalette p)
        {
            palette = p;
            header = new PaneButton("Выберите значение  ▾", p) { Focusable = true, MinHeight = 30, Margin = new Thickness(0) };
            header.CompactText();
            choices = new StackPanel { Visibility = Visibility.Collapsed, Margin = new Thickness(0,4,0,0) };
            var list = new StackPanel();
            choices.Children.Add(new ScrollViewer { Content = list, MaxHeight = 240, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
            ItemsPanel = list;
            Children.Add(header);
            Children.Add(choices);
            header.Click += Toggle;
            header.KeyDown += (s,e) => { if(e.Key == Key.Enter || e.Key == Key.Space) { e.Handled = true; Toggle(); } };
            PreviewKeyDown += (s,e) => { if(e.Key == Key.Escape && choices.Visibility == Visibility.Visible) { e.Handled = true; Close(); header.Focus(); } };
        }

        StackPanel ItemsPanel { get; }
        public void SetItems(IEnumerable<string> values, int index)
        {
            items.Clear(); items.AddRange(values);
            buttons.Clear(); ItemsPanel.Children.Clear();
            for(int i=0;i<items.Count;i++)
            {
                int n=i;
                var b=new PaneButton(items[i],palette,items[i]) { Focusable=true, MinHeight=28, Margin=new Thickness(0,2,0,0) };
                b.CompactText();
                b.Click += () => Select(n,true);
                b.KeyDown += (s,e) => { if(e.Key==Key.Enter || e.Key==Key.Space) { e.Handled=true; Select(n,true); } };
                buttons.Add(b); ItemsPanel.Children.Add(b);
            }
            Select(index,false);
        }
        public void Select(int index, bool notify=false)
        {
            if(index < -1 || index >= items.Count) throw new ArgumentOutOfRangeException(nameof(index));
            bool changed=selected!=index;
            selected=index;
            Close();
            for(int i=0;i<buttons.Count;i++) buttons[i].Active=i==selected;
            if(notify) header.Focus();
            if(changed && notify) SelectionChanged?.Invoke(selected);
            if(notify) SelectionConfirmed?.Invoke(selected);
        }
        void Toggle()
        {
            if(choices.Visibility==Visibility.Visible) Close();
            else { choices.Visibility=Visibility.Visible; UpdateHeader(); if(buttons.Count>0) buttons[Math.Max(0,selected)].Focus(); }
        }
        void Close() { choices.Visibility=Visibility.Collapsed; UpdateHeader(); }
        void UpdateHeader()
        {
            string label=selected<0?"Выберите значение":items[selected];
            header.Text=label+(choices.Visibility==Visibility.Visible?"  ▴":"  ▾");
            header.ToolTip=label;
        }
    }
}
