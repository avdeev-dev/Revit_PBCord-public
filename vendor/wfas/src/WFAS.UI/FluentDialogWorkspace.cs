// Adapted from PBCord 42dc8238e64c42f7a545915fd37a0c8523dd1e41
using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace WFAS.UI
{
    // Shared WPF workspace for modal coordination tools. No Revit API calls.
    internal sealed class FluentDialogWorkspace : Grid
    {
        readonly PanePalette palette;
        readonly WrapPanel navigation;
        readonly ScrollViewer viewport;
        readonly List<PaneButton> tabs = new List<PaneButton>();
        readonly List<FrameworkElement> pages = new List<FrameworkElement>();
        public event Action Confirm;
        public event Action Cancel;

        public FluentDialogWorkspace(string title, string subtitle, PanePalette p, string confirmText = "Проверить")
        {
            palette = p;
            Background = p.Bg;
            UseLayoutRounding = true;
            RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var heading = new StackPanel { Margin = new Thickness(20,16,20,12) };
            heading.Children.Add(new TextBlock { Text=title, FontSize=21, FontWeight=FontWeights.SemiBold, Foreground=p.Text, TextWrapping=TextWrapping.Wrap });
            heading.Children.Add(new TextBlock { Text=subtitle, Foreground=p.Text2, TextWrapping=TextWrapping.Wrap, Margin=new Thickness(0,4,0,0) });
            Children.Add(heading);
            navigation = new WrapPanel { Margin=new Thickness(20,0,20,8) };
            SetRow(navigation,1); Children.Add(navigation);
            viewport = new ScrollViewer { Margin=new Thickness(20,0,20,8), VerticalScrollBarVisibility=ScrollBarVisibility.Auto, HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled };
            SetRow(viewport,2); Children.Add(viewport);
            var footer = new WrapPanel { HorizontalAlignment=HorizontalAlignment.Right, Margin=new Thickness(20,8,20,12) };
            var cancel = new PaneButton("Отмена",p) { Focusable=true, MinWidth=110, MinHeight=34 };
            var confirm = new PaneButton(confirmText,p) { Focusable=true, MinWidth=130, MinHeight=34, Active=true };
            Bind(cancel,()=>Cancel?.Invoke()); Bind(confirm,()=>Confirm?.Invoke());
            footer.Children.Add(cancel); footer.Children.Add(confirm);
            SetRow(footer,3); Children.Add(footer);
        }

        static void Bind(PaneButton button, Action action)
        {
            button.Click += action;
            button.KeyDown += (s,e) => { if(e.Key==Key.Enter || e.Key==Key.Space) { e.Handled=true; action(); } };
        }

        public void AddPage(string title, FrameworkElement content)
        {
            if(content==null) throw new ArgumentNullException(nameof(content));
            int index=pages.Count;
            pages.Add(content);
            var tab=new PaneButton(title,palette) { Focusable=true, MinHeight=34 };
            Bind(tab,()=>ShowPage(index));
            tabs.Add(tab); navigation.Children.Add(tab);
            if(index==0) ShowPage(0);
        }

        void ShowPage(int index)
        {
            viewport.Content=pages[index];
            viewport.ScrollToTop();
            for(int i=0;i<tabs.Count;i++) tabs[i].Active=i==index;
        }

        public StackPanel AddCard(Panel parent,string title)
        {
            var body=new StackPanel();
            body.Children.Add(new TextBlock { Text=title, Foreground=palette.Text, FontWeight=FontWeights.SemiBold, FontSize=14, TextWrapping=TextWrapping.Wrap, Margin=new Thickness(0,0,0,10) });
            parent.Children.Add(new Border { Child=body, Background=palette.Card, BorderBrush=palette.Border, BorderThickness=new Thickness(1), CornerRadius=new CornerRadius(8), Padding=new Thickness(14), Margin=new Thickness(0,0,0,10) });
            return body;
        }
    }
}
