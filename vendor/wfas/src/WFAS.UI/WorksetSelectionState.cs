// Adapted from PBCord 42dc8238e64c42f7a545915fd37a0c8523dd1e41
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace WFAS.UI
{
    // UI-independent workset selection, shared by coordination checks.
    internal sealed class WorksetSelectionState
    {
        internal sealed class Item
        {
            internal string Name {get;}
            internal string Key {get;}
            internal bool Included {get;set;}
            internal Item(string name,string key,bool included){Name=name;Key=key;Included=included;}
        }
        internal sealed class Model
        {
            internal string Name {get;}
            internal List<Item> Items {get;}=new List<Item>();
            internal Model(string name){Name=name;}
            internal bool? Included => Items.All(x=>x.Included)?true:Items.All(x=>!x.Included)?(bool?)false:null;
            internal void SetAll(bool included){foreach(var item in Items)item.Included=included;}
        }
        internal List<Model> Models {get;}=new List<Model>();
        internal static string Key(string model,string name) =>
            Convert.ToBase64String(Encoding.UTF8.GetBytes(model??""))+":"+Convert.ToBase64String(Encoding.UTF8.GetBytes(name??""));
        readonly HashSet<string> unavailable=new HashSet<string>();
        internal HashSet<string> Excluded()=>new HashSet<string>(unavailable.Concat(Models.SelectMany(m=>m.Items).Where(x=>!x.Included).Select(x=>x.Key)));
        internal void SetAll(bool included){foreach(var model in Models)model.SetAll(included);}
        internal void Load(IEnumerable<(string key,string name,IEnumerable<string> worksets)> models,HashSet<string> excluded,bool legacy)
        {
            var keep=excluded??Excluded();
            unavailable.Clear();
            if(!legacy)unavailable.UnionWith(keep);
            Models.Clear();
            foreach(var source in models)
            {
                var model=new Model(source.name);
                foreach(var name in source.worksets.Distinct())
                {
                    var key=Key(source.key,name);
                    model.Items.Add(new Item(name,key,!keep.Contains(legacy?name:key)));
                    unavailable.Remove(key);
                }
                if(model.Items.Count>0)Models.Add(model);
            }
        }
    }
}
