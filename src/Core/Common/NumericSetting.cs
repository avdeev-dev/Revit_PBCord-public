namespace PBCord
{
    internal sealed class NumericSetting
    {
        internal decimal Minimum {get;set;}
        internal decimal Maximum {get;set;}
        internal decimal Increment {get;set;}=1;
        internal decimal Value {get;set;}
        internal bool Enabled {get;set;}=true;
        internal string Hint {get;set;}
    }
}
