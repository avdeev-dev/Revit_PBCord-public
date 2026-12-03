using System.Globalization;
namespace WFAS.Mvvm
{
    // Culture-aware decimal validation, independent of WPF and Revit.
    public static class NumericValidation
    {
        public static bool TryParse(string text,decimal minimum,decimal maximum,CultureInfo culture,out decimal value)
        {
            return decimal.TryParse(text,NumberStyles.Number,culture,out value)&&value>=minimum&&value<=maximum;
        }
    }
}
