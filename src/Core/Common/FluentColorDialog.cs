using System.Drawing;
using System.Windows;
namespace PBCord
{
    // Compatibility adapter; actual dialog is provided by the pinned WFAS platform.
    internal static class FluentColorDialog
    {
        internal static Color? Pick(Color initial,Window owner)
            => WFAS.UI.FluentColorDialog.Pick(initial,owner,WFAS.UI.PanePalette.Make(FluentTheme.RevitDark()));
    }
}
