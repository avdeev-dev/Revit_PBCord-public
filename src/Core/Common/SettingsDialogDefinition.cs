using System;
using System.Collections.Generic;
namespace PBCord
{
    internal sealed class SettingsDialogDefinition
    {
        internal readonly string Title,Subtitle,ProfileName;
        internal readonly string[] ProfileKeys;
        internal readonly int[][] Sections;
        internal readonly Func<bool> Accept;
        internal readonly Action<SettingsButton> ButtonAction;
        internal readonly IEnumerable<WFAS.UI.FluentModelRow> Models;
        internal readonly int ModelGroup,WorksetGroup,CategoryGroup;
        internal readonly WFAS.UI.WorksetSelectionState Worksets;
        internal readonly CategorySelectionState Categories;
        internal SettingsDialogDefinition(string title,string subtitle,int[][] sections,Func<bool> accept,Action<SettingsButton> buttonAction,IEnumerable<WFAS.UI.FluentModelRow> models,int modelGroup,WFAS.UI.WorksetSelectionState worksets,int worksetGroup,CategorySelectionState categories,int categoryGroup,string profileName,string[] profileKeys)
        {
            Title=title;Subtitle=subtitle;ProfileName=profileName;ProfileKeys=profileKeys;Sections=sections;Accept=accept;ButtonAction=buttonAction;Models=models;ModelGroup=modelGroup;Worksets=worksets;WorksetGroup=worksetGroup;Categories=categories;CategoryGroup=categoryGroup;
        }
    }
}
