using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Windows.Forms;

namespace PBCord
{
    internal sealed class ModelWorksetTree : TreeView
    {
        bool updating;
        internal ModelWorksetTree()
        {
            CheckBoxes=true; HideSelection=false;
            AfterCheck+=(s,e)=>{
                if(updating || e.Node==null)return;
                updating=true;
                try {
                    if(e.Node.Parent==null) foreach(TreeNode child in e.Node.Nodes) child.Checked=e.Node.Checked;
                    else e.Node.Parent.Checked=e.Node.Parent.Nodes.Cast<TreeNode>().All(n=>n.Checked);
                    UpdateCaption(e.Node.Parent??e.Node);
                } finally { updating=false; }
            };
        }
        static void UpdateCaption(TreeNode root)
        {
            int count=root.Nodes.Cast<TreeNode>().Count(n=>n.Checked);
            root.Text=(string)root.Tag+"  ("+count+"/"+root.Nodes.Count+")";
        }
        internal static string Key(string model,string name) =>
            WorksetSelectionState.Key(model,name);
        internal HashSet<string> Excluded() => new HashSet<string>(Nodes.Cast<TreeNode>().SelectMany(n=>n.Nodes.Cast<TreeNode>()).Where(n=>!n.Checked).Select(n=>(string)n.Tag));
        internal void SetAll(bool value)
        {
            updating=true;
            try { foreach(TreeNode n in Nodes) { n.Checked=value; foreach(TreeNode child in n.Nodes) child.Checked=value; UpdateCaption(n); } }
            finally { updating=false; }
        }
        internal void LoadModels(IEnumerable<(string key,string name,IEnumerable<string> worksets)> models,HashSet<string> excluded,bool legacy)
        {
            var keep=excluded??Excluded();
            updating=true; BeginUpdate();
            try {
                Nodes.Clear();
                foreach(var model in models)
                {
                    var root=new TreeNode(model.name){Tag=model.name};
                    foreach(var name in model.worksets)
                    {
                        var key=Key(model.key,name);
                        root.Nodes.Add(new TreeNode(name){Tag=key,Checked=!keep.Contains(legacy?name:key)});
                    }
                    if(root.Nodes.Count==0) continue;
                    root.Checked=root.Nodes.Cast<TreeNode>().All(n=>n.Checked);
                    UpdateCaption(root);
                    Nodes.Add(root);
                }
            } finally { EndUpdate(); updating=false; }
        }
    }
}
