using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace PBCord
{
    // Native WinForms layout: no external UI runtime, no Revit API or model writes.
    internal static class FluentWorkspace
    {
        internal static void Arrange(Form f, string title, string subtitle, params int[][] sections)
        {
            var groups = f.Controls.OfType<GroupBox>().OrderBy(g => g.Top).ThenBy(g => g.Left).ToArray();
            var ok = f.AcceptButton as Button;
            var cancel = f.CancelButton as Button;
            var existingTabs = f.Controls.OfType<TabControl>().FirstOrDefault();
            var original = f.ClientSize;
            f.SuspendLayout();
            try
            {
                f.AutoScroll = false;
                f.AutoScrollMinSize = Size.Empty;
                f.FormBorderStyle = FormBorderStyle.Sizable;
                f.ShowInTaskbar = false;
                f.MaximizeBox = false;
                var header = new Panel { Dock = DockStyle.Top, Height = 76, Padding = new Padding(16, 8, 16, 8) };
                var heading = new Label { Dock = DockStyle.Top, Height = 34, Text = title, Font = new Font("Segoe UI Semibold", 16f), AutoEllipsis = true };
                heading.Disposed += (s,e) => heading.Font.Dispose();
                var desc = new Label { Dock = DockStyle.Fill, Text = subtitle, ForeColor = SystemColors.GrayText, AutoEllipsis = true };
                header.Controls.Add(desc); header.Controls.Add(heading);
                var footer = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 58, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(12, 10, 12, 6), WrapContents = false };
                foreach (var b in new[] { cancel, ok }) if (b != null) { b.Dock = DockStyle.None; b.Anchor = AnchorStyles.Top | AnchorStyles.Left; b.Size = new Size(132, 34); footer.Controls.Add(b); }
                var palette = FluentTheme.Make(FluentTheme.RevitDark());
                var workspace = new TableLayoutPanel { Dock=DockStyle.Fill, ColumnCount=1, RowCount=2, BackColor=palette.Bg, Margin=new Padding(0) };
                workspace.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,100));
                workspace.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                workspace.RowStyles.Add(new RowStyle(SizeType.Percent,100));
                var nav = new FlowLayoutPanel { Dock=DockStyle.Fill, AutoSize=true, AutoSizeMode=AutoSizeMode.GrowAndShrink, WrapContents=true, Padding=new Padding(12,4,12,4), BackColor=palette.Bg };
                var content = new Panel { Dock=DockStyle.Fill, BackColor=palette.Bg };
                workspace.Controls.Add(nav,0,0); workspace.Controls.Add(content,0,1);
                var pages = new System.Collections.Generic.List<Panel>();
                var buttons = new System.Collections.Generic.List<Button>();
                string[] names = { "Источники и зоны", "Модели и категории", "Оформление и отметки" };
                void SelectPage(int index)
                {
                    for(int j=0;j<pages.Count;j++)
                    {
                        pages[j].Visible=j==index;
                        buttons[j].BackColor=j==index?palette.Accent:palette.Ctl;
                        buttons[j].ForeColor=j==index?palette.OnAccent:palette.Text;
                        buttons[j].Invalidate();
                    }
                    pages[index].BringToFront();
                }
                void AddPage(string name, Control[] controls)
                {
                    int index=pages.Count;
                    var page=new Panel { Dock=DockStyle.Fill, AutoScroll=true, BackColor=palette.Bg, Visible=false };
                    var flow=new FlowLayoutPanel { AutoSize=true, AutoSizeMode=AutoSizeMode.GrowAndShrink, WrapContents=true, FlowDirection=FlowDirection.LeftToRight, Padding=new Padding(12), BackColor=palette.Bg };
                    foreach(var c in controls)
                    {
                        if(c is GroupBox g) g.Height=Math.Max(g.Height,g.Controls.Cast<Control>().Select(x=>x.Bottom).DefaultIfEmpty(0).Max()+12);
                        c.Dock=DockStyle.None; c.Anchor=AnchorStyles.Top|AnchorStyles.Left; c.Margin=new Padding(0,0,12,12);
                        flow.Controls.Add(c);
                    }
                    page.Controls.Add(flow);
                    void Reflow()
                    {
                        int widest=controls.Select(c=>c.Width+c.Margin.Horizontal).DefaultIfEmpty(0).Max()+flow.Padding.Horizontal;
                        int width=Math.Max(widest,page.ClientSize.Width-SystemInformation.VerticalScrollBarWidth);
                        if(flow.MaximumSize.Width!=width) flow.MaximumSize=new Size(width,0);
                    }
                    page.SizeChanged+=(o,e)=>Reflow();
                    Reflow();
                    content.Controls.Add(page); pages.Add(page);
                    var button=new Button { Text=name, AutoSize=true, MinimumSize=new Size(150,34), FlatStyle=FlatStyle.Flat, UseVisualStyleBackColor=false, BackColor=palette.Ctl, ForeColor=palette.Text, Margin=new Padding(0,0,6,4) };
                    button.FlatAppearance.BorderColor=palette.CtlBorder;
                    button.Click+=(o,e)=>SelectPage(index);
                    nav.Controls.Add(button); buttons.Add(button);
                    ImproveFields(page);
                }
                if(existingTabs==null)
                    for(int i=0;i<sections.Length;i++) AddPage(names[i],sections[i].Select(n=>(Control)groups[n]).ToArray());
                else
                {
                    foreach(TabPage old in existingTabs.TabPages) AddPage(old.Text,old.Controls.Cast<Control>().ToArray());
                    existingTabs.Visible=false;
                }
                foreach(Control c in f.Controls.Cast<Control>().ToArray())
                    if(c is VisualizationPicker) { c.Visible=false; c.TabStop=false; }
                f.Controls.Add(workspace); f.Controls.Add(footer); f.Controls.Add(header);
                header.SendToBack(); footer.SendToBack(); workspace.BringToFront();
                f.ClientSize=new Size(Math.Max(original.Width+40,780),680);
                f.MinimumSize=new Size(520,420);
                if(pages.Count>0)
                {
                    SelectPage(0);
                    f.Shown+=(o,e)=>SelectPage(0);
                }
                f.AcceptButton = ok; f.CancelButton = cancel;
            }
            finally { f.ResumeLayout(true); }
            f.Shown += (s,e) => FitScreen(f);
            // Let WinForms process the native DPI transition; avoid resizing during WM_DPICHANGED.
            f.ResizeEnd += (s,e) => { if (!f.IsDisposed) FitScreen(f); };
        }
        static void ImproveFields(Control parent)
        {
            var tips = UiTips.New();
            foreach (Control c in parent.Controls)
            {
                if (c is Label label && !string.IsNullOrEmpty(label.Text))
                    tips.SetToolTip(label, label.Text);
                if (c is ComboBox combo)
                {
                    combo.DropDown += (sender, args) =>
                    {
                        int width = combo.Width;
                        foreach (var item in combo.Items)
                            width = Math.Max(width, TextRenderer.MeasureText(combo.GetItemText(item), combo.Font).Width + SystemInformation.VerticalScrollBarWidth + 16);
                        combo.DropDownWidth = Math.Max(combo.Width, Math.Min(width, Screen.FromControl(combo).WorkingArea.Width - 24));
                    };
                    void UpdateTip() { tips.SetToolTip(combo, combo.Text); }
                    combo.TextChanged += (sender, args) => UpdateTip();
                    UpdateTip();
                }
                if (!(c is ComboBox || c is DataGridView || c is NumericUpDown || c is TextBoxBase))
                    ImproveFields(c);
            }
        }
        static void FitScreen(Form f)
        {
            var a = Screen.FromControl(f).WorkingArea;
            f.Size = new Size(Math.Min(f.Width, a.Width), Math.Min(f.Height, a.Height));
            f.Location = new Point(Math.Max(a.Left, Math.Min(f.Left, a.Right-f.Width)), Math.Max(a.Top, Math.Min(f.Top, a.Bottom-f.Height)));
        }
    }
}
