using System.Collections.Generic;
namespace PBCord
{
    internal sealed class CategorySelectionState
    {
        internal sealed class Item : WFAS.Mvvm.ObservableObject
        {
            public string Name {get;set;}
            bool included;
            public bool Included {get=>included;set=>Set(ref included,value);}
        }
        internal List<Item> Items {get;}=new List<Item>();
        internal void Add(string name,bool included)=>Items.Add(new Item{Name=name,Included=included});
        internal bool GetItemChecked(int index)=>Items[index].Included;
        internal void SetItemChecked(int index,bool included)=>Items[index].Included=included;
    }
}
