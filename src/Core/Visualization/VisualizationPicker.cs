using System.Drawing;
using System.Windows.Forms;
namespace PBCord {
    internal sealed class VisualizationPicker : Panel {
        readonly ComboBox mode;
        internal bool UseAvf => mode.SelectedIndex == 1;
        internal bool UseSurface => mode.SelectedIndex == 2;
        internal bool UseProjection => mode.SelectedIndex == 3;
        internal VisualizationPicker(int x, int y, int width, bool surface = false) {
            Location = new Point(x,y); Size = new Size(width,48);
            var label = new Label { Text = "Визуализация:", Left = 0, Top = 4, Width = 120, Height = 22 };
            mode = new ComboBox { Left = 124, Top = 0, Width = width-130, DropDownStyle = ComboBoxStyle.DropDownList };
            mode.Items.Add("Заливки и марки (PDF / DWG)");
            var hint = new Label { Left = 0, Top = 26, Width = width-4, Height = 22, Text = "Штатная графика Revit; AVF отключён." };
            Controls.AddRange(new Control[] { label, mode, hint });
            mode.SelectedIndex = 0;
        }
    }
}
