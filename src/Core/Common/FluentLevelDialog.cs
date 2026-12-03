using System.Collections.Generic;
using W=System.Windows;
namespace PBCord
{
    internal static class FluentLevelDialog
    {
        internal static HashSet<string> Pick(W.Window owner,string title,string hint,IEnumerable<(string name,double mm)> levels,HashSet<string> selected)
            => WFAS.UI.FluentLevelDialog.Pick(owner,title,hint,levels,selected,WFAS.UI.PanePalette.Make(FluentTheme.RevitDark()));
    }
}
