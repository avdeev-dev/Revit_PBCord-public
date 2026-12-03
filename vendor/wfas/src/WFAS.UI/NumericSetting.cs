// Adapted from PBCord 42dc8238e64c42f7a545915fd37a0c8523dd1e41
using System.ComponentModel;
namespace WFAS.UI
{
    internal sealed class NumericSetting : INotifyPropertyChanged
    {
        internal decimal Minimum {get;set;}
        internal decimal Maximum {get;set;}
        internal decimal Increment {get;set;}=1;
        internal decimal Value {get;set;}
        bool enabled=true;
        public bool Enabled {get=>enabled;set{if(enabled==value)return;enabled=value;PropertyChanged?.Invoke(this,new PropertyChangedEventArgs(nameof(Enabled)));}}
        internal string Hint {get;set;}
        public event PropertyChangedEventHandler PropertyChanged;
    }
}
