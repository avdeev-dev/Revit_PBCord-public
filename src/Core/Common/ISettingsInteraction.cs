using System.Collections.Generic;
using System.Drawing;
namespace PBCord
{
    internal interface ISettingsInteraction
    {
        void Busy(bool busy);
        void Warn(string message,string title);
        Color? PickColor(Color initial);
        HashSet<string> PickRoomGroups(IEnumerable<(string name,int count)> groups,HashSet<string> selected);
        HashSet<string> PickLevels(string title,string hint,IEnumerable<(string name,double mm)> levels,HashSet<string> selected);
    }
}
