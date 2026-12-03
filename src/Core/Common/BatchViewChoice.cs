using System;

namespace PBCord
{
    // Pure UI row: no Revit API references. Index maps to the original ordered view list.
    internal sealed class BatchViewChoice : WFAS.Mvvm.ObservableObject
    {
        internal int Index { get; }
        public string Label { get; }
        bool selected;
        public bool Selected { get=>selected; set=>Set(ref selected,value); }
        internal BatchViewChoice(int index,string label,bool selected)
        {
            Index=index;Label=label??"";this.selected=selected;
        }
        internal bool Matches(string query)=>
            string.IsNullOrWhiteSpace(query)||Label.IndexOf(query.Trim(),StringComparison.CurrentCultureIgnoreCase)>=0;
    }
}
