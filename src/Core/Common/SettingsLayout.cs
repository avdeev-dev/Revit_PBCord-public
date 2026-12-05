using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
namespace PBCord
{
    // Plain layout metadata, not a native control or window.
    public class SettingsNode : WFAS.Mvvm.ObservableObject
    {
        public int Left,Top,Width,Height;
        public int Bottom => Top + Height;
        string text="",hint;
        bool enabled=true;
        public string Text {get=>text;set=>Set(ref text,value);}
        public string Hint {get=>hint;set=>Set(ref hint,value);}
        public bool Enabled {get=>enabled;set=>Set(ref enabled,value);}
        public bool AutoEllipsis;
        public object Tag;
        public Color ForeColor;
        Color backColor;
        public Color BackColor {get=>backColor;set=>Set(ref backColor,value);}
        public SettingsChildren Controls {get;}
        public SettingsNode(){Controls=new SettingsChildren(this);}
        internal SettingsNode Parent;
    }
    public sealed class SettingsChildren : List<SettingsNode>
    {
        readonly SettingsNode parent;
        internal SettingsChildren(SettingsNode parent){this.parent=parent;}
        public new void Add(SettingsNode node){node.Parent=parent;base.Add(node);}
        public new void AddRange(IEnumerable<SettingsNode> nodes){foreach(var n in nodes)Add(n);}
    }
    internal sealed class SettingsGroup : SettingsNode {}
    internal sealed class SettingsPanel : SettingsNode {}
    internal sealed class SettingsLabel : SettingsNode {}
    internal sealed class SettingsText : SettingsNode {}
    internal enum SettingsAction { None, SelectAllWorksets, ClearWorksets, RefreshWorksets, PickLevels, PickColor, PickRoomGroups }
    internal sealed class SettingsButton : SettingsNode { internal SettingsAction Action; }
    internal class SettingsToggle : SettingsNode
    {
        bool value;
        public event EventHandler CheckedChanged;
        public virtual bool Checked {get=>value;set{if(Set(ref this.value,value))CheckedChanged?.Invoke(this,EventArgs.Empty);}}
    }
    internal sealed class SettingsRadio : SettingsToggle
    {
        public override bool Checked
        {
            get=>base.Checked;
            set{if(value&&Parent!=null)foreach(var other in Parent.Controls.OfType<SettingsRadio>())if(other!=this)other.Checked=false;base.Checked=value;}
        }
    }
    public class SettingsLayout : SettingsNode, IDisposable
    {
        internal ISettingsInteraction Interaction;
        public void Dispose(){Interaction=null;}
        internal void WarnMessage(string message)
        {
            Interaction?.Warn(message,Text);
        }
    }
}
