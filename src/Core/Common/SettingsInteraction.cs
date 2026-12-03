using System;
using System.Collections.Generic;
using System.Drawing;
namespace PBCord
{
    internal sealed class WpfSettingsInteraction : ISettingsInteraction
    {
        readonly System.Windows.Window window;
        internal WpfSettingsInteraction(System.Windows.Window window){this.window=window;}
        public void Busy(bool busy){window.Cursor=busy?System.Windows.Input.Cursors.Wait:null;}
        public void Warn(string message,string title)=>System.Windows.MessageBox.Show(window,message,title,System.Windows.MessageBoxButton.OK,System.Windows.MessageBoxImage.Warning);
        public Color? PickColor(Color initial)=>FluentColorDialog.Pick(initial,window);
        public HashSet<string> PickLevels(string title,string hint,IEnumerable<(string name,double mm)> levels,HashSet<string> selected)=>FluentLevelDialog.Pick(window,title,hint,levels,selected);
    }
}
