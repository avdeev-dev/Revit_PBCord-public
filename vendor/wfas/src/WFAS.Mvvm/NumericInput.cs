using System;
using System.Globalization;
namespace WFAS.Mvvm
{
    // Keeps invalid input visible without overwriting the last valid numeric value.
    public sealed class NumericInput : ObservableObject
    {
        readonly decimal minimum,maximum;
        readonly CultureInfo culture;
        readonly Action<decimal> apply;
        string text;
        public NumericInput(decimal value,decimal minimum,decimal maximum,CultureInfo culture,Action<decimal> apply)
        {
            this.minimum=minimum;this.maximum=maximum;this.culture=culture;this.apply=apply;
            text=value.ToString(culture);
        }
        public string Text
        {
            get=>text;
            set
            {
                if(!Set(ref text,value))return;
                if(NumericValidation.TryParse(text,minimum,maximum,culture,out var parsed))apply(parsed);
                Raise(nameof(IsValid));
            }
        }
        public bool IsValid=>NumericValidation.TryParse(text,minimum,maximum,culture,out _);
    }
}
