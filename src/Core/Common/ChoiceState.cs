using System;
using System.Collections.Generic;

namespace PBCord
{
    internal sealed class ChoiceState : WFAS.Mvvm.ObservableObject
    {
        internal sealed class Choices : IReadOnlyList<object>
        {
            readonly ChoiceState owner;
            readonly List<object> values=new List<object>();
            public int Count=>values.Count;
            public object this[int index]=>values[index];
            public IEnumerator<object> GetEnumerator()=>values.GetEnumerator();
            System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator()=>GetEnumerator();
            internal int FindIndex(Predicate<object> predicate)=>values.FindIndex(predicate);
            internal Choices(ChoiceState owner){this.owner=owner;}
            public void Clear(){values.Clear();owner.SelectedIndex=-1;owner.NotifyItems();}
            public void Add(object item){values.Add(item);owner.NotifyItems();}
            public void AddRange(IEnumerable<object> items){values.AddRange(items);owner.NotifyItems();}
        }
        internal event EventHandler ItemsChanged;
        internal long Revision { get; private set; }
        internal bool CanSelectFrom(long renderedRevision, int index) =>
            renderedRevision == Revision && index >= 0 && index < Items.Count;
        void NotifyItems(){Revision++;ItemsChanged?.Invoke(this,EventArgs.Empty);}
        internal Choices Items {get;}
        internal ChoiceState(){Items=new Choices(this);}
        int selected=-1;
        string text="";
        bool enabled=true;
        public bool Enabled {get=>enabled;set=>Set(ref enabled,value);}
        internal bool Editable {get;set;}
        internal event EventHandler SelectedIndexChanged;
        public int SelectedIndex
        {
            get=>selected;
            set
            {
                if(value < -1 || value >= Items.Count)throw new ArgumentOutOfRangeException(nameof(value));
                if(selected==value)return;
                selected=value;
                Revision++;
                text=SelectedItem?.ToString()??"";
                Raise(nameof(SelectedIndex)); Raise(nameof(Text));
                SelectedIndexChanged?.Invoke(this,EventArgs.Empty);
            }
        }
        internal object SelectedItem=>selected>=0&&selected<Items.Count?Items[selected]:null;
        public string Text
        {
            get=>text;
            set
            {
                var next=value??"";
                int index=Items.FindIndex(x=>string.Equals(x?.ToString(),next,StringComparison.Ordinal));
                SelectedIndex=index;
                if(text!=next){text=next;Raise(nameof(Text));}
            }
        }
    }
}
