using System;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;
using W=System.Windows;
using C=System.Windows.Controls;
using F=System.Windows.Forms;
using System.Windows.Interop;

namespace PBCord
{
    // WPF presentation over existing settings state. No WinForms controls are hosted visually.
    internal sealed class FluentSettingsPresenter
    {
        readonly PanePalette p=PanePalette.Make(FluentTheme.RevitDark());
        readonly List<Func<bool>> validate=new List<Func<bool>>();
        bool closed;
        readonly DialogCleanup detach=new DialogCleanup();
        readonly HashSet<W.FrameworkElement> boundViews=new HashSet<W.FrameworkElement>();
        void Change(Action a){if(!closed)a();}
        internal static F.DialogResult Show(SettingsLayout state,F.IWin32Window owner,SettingsDialogDefinition d)
            => Show(state,owner,d.Title,d.Subtitle,d.Sections,d.Accept,d.ButtonAction,d.Models,d.ModelGroup,d.Worksets,d.WorksetGroup,d.Categories,d.CategoryGroup,d.ProfileName,d.ProfileKeys);
        internal static F.DialogResult Show(SettingsLayout state,F.IWin32Window owner,string title,string subtitle,int[][] sections,Func<bool> accept,Action<SettingsButton> buttonAction,IEnumerable<WFAS.UI.FluentModelRow> models,int modelGroup,WFAS.UI.WorksetSelectionState worksets,int worksetGroup,CategorySelectionState categories,int categoryGroup,string profileName,string[] profileKeys)
        {
            var presenter=new FluentSettingsPresenter { modelRows=models, modelGroupIndex=modelGroup, invokeButton=buttonAction, worksetState=worksets, worksetGroupIndex=worksetGroup, categoryState=categories, categoryGroupIndex=categoryGroup };
            return presenter.Run(state,owner,title,subtitle,sections,accept,profileName,profileKeys);
        }
        F.DialogResult Run(SettingsLayout state,F.IWin32Window owner,string title,string subtitle,int[][] sections,Func<bool> accept,string profileName,string[] profileKeys)
        {
            var window=new W.Window{Title=title,Width=1000,Height=720,MinWidth=540,MinHeight=440,ShowInTaskbar=false,
                Background=p.Bg,Foreground=p.Text,FontSize=13,WindowStartupLocation=W.WindowStartupLocation.CenterOwner};
            detach.Add(()=>window.Content=null);
            try {
            new WindowInteropHelper(window).Owner=owner.Handle;
            var workspace=new WFAS.UI.FluentDialogWorkspace(title,subtitle,WFAS.UI.PanePalette.Make(FluentTheme.RevitDark()));
            var groups=state.Controls.OfType<SettingsGroup>().OrderBy(g=>g.Top).ThenBy(g=>g.Left).ToArray();
            string[] names={"Источники и зоны","Модели и категории","Оформление и отметки"};
            for(int i=0;i<sections.Length;i++)
            {
                var page=new C.StackPanel();
                foreach(int n in sections[i])
                {
                    var group=groups[n];
                    var card=workspace.AddCard(page,group.Text);
                    if(n==worksetGroupIndex)
                    {
                        var worksetView=new WFAS.UI.FluentWorksetView(worksetState,WFAS.UI.PanePalette.Make(FluentTheme.RevitDark()));
                        card.Children.Add(worksetView);
                        refreshWorksets=worksetView.Refresh;
                        rebuildWorksets=worksetView.Rebuild;
                    }
                    if(n==modelGroupIndex)card.Children.Add(new WFAS.UI.FluentModelView(modelRows,WFAS.UI.PanePalette.Make(FluentTheme.RevitDark())));
                    if(n==categoryGroupIndex)
                        foreach(var item in categoryState.Items)
                        {
                            var check=Check(item.Name,item.Included);
                            Bind(check,C.Primitives.ToggleButton.IsCheckedProperty,item,nameof(CategorySelectionState.Item.Included),true);
                            card.Children.Add(check);
                        }
                    RenderChildren(group,card);
                }
                workspace.AddPage(names[i],page);
            }
            var profilePage=new C.StackPanel();
            var profileCard=workspace.AddCard(profilePage,"Перенос сохранённых настроек");
            void AddTransfer(C.Panel transferCard,string fileName,string[] required)
            {
            var profilePath=System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),"PBCord",fileName);
            /* profile transfer */
            transferCard.Children.Add(new C.TextBlock{Text="Экспорт сохраняет последний записанный профиль. Импорт заменяет его после проверки; текущие несохранённые изменения будут отменены. После импорта откройте инструмент заново.",TextWrapping=W.TextWrapping.Wrap,Foreground=p.Text2});
            var export=new PaneButton("Экспорт настроек",p){MinHeight=32,Margin=new W.Thickness(0,8,0,4)};
            export.Click+=()=>{
                try{
                    var dialog=new Microsoft.Win32.SaveFileDialog{FileName=fileName,Filter="Профиль PBCord (*.ini)|*.ini",DefaultExt=".ini",AddExtension=true,OverwritePrompt=true};
                    if(dialog.ShowDialog(window)!=true)return;
                    LegacySettingsStore.Export(profilePath,dialog.FileName,required);
                    W.MessageBox.Show(window,"Настройки экспортированы.",title);
                }catch(Exception ex){W.MessageBox.Show(window,"Не удалось экспортировать настройки: "+ex.GetType().Name,title);}
            };
            var import=new PaneButton("Импорт настроек",p){MinHeight=32,Margin=new W.Thickness(0,4,0,4)};
            import.Click+=()=>{
                try{
                    var dialog=new Microsoft.Win32.OpenFileDialog{Filter="Профиль PBCord (*.ini)|*.ini",CheckFileExists=true};
                    if(dialog.ShowDialog(window)!=true)return;
                    if(W.MessageBox.Show(window,"Заменить сохранённые настройки и закрыть окно без запуска проверки?",title,W.MessageBoxButton.YesNo,W.MessageBoxImage.Warning,W.MessageBoxResult.No)!=W.MessageBoxResult.Yes)return;
                    LegacySettingsStore.Import(profilePath,dialog.FileName,required);
                    W.MessageBox.Show(window,"Настройки импортированы. Откройте инструмент повторно.",title);
                    window.DialogResult=false;
                }catch(Exception ex){W.MessageBox.Show(window,"Не удалось импортировать настройки: "+ex.GetType().Name,title);}
            };
            transferCard.Children.Add(export);transferCard.Children.Add(import);
            }
            AddTransfer(profileCard,profileName,profileKeys);
            var linksCard=workspace.AddCard(profilePage,"Общие настройки связей");
            AddTransfer(linksCard,"links.ini",new[]{"LinkedViewPattern","SetByHost"});
            workspace.AddPage("Профиль",profilePage);
            var cancelCommand=new WFAS.Mvvm.RelayCommand(()=>window.DialogResult=false);
            var confirmCommand=new WFAS.Mvvm.RelayCommand(()=>{
                if(validate.Any(v=>!v())){W.MessageBox.Show(window,"Проверьте допустимые значения числовых полей.",title);return;}
                if(accept())window.DialogResult=true;
            });
            Action onCancel=()=>Change(()=>cancelCommand.Execute(null));
            Action onConfirm=()=>Change(()=>confirmCommand.Execute(null));
            System.Windows.Input.KeyEventHandler onKey=(s,e)=>{if(!closed&&e.Key==System.Windows.Input.Key.Escape&&!e.Handled){e.Handled=true;window.DialogResult=false;}};
            workspace.Cancel+=onCancel;
            workspace.Confirm+=onConfirm;
            window.PreviewKeyDown+=onKey;
            detach.Add(()=>workspace.Cancel-=onCancel);
            detach.Add(()=>workspace.Confirm-=onConfirm);
            detach.Add(()=>window.PreviewKeyDown-=onKey);
            window.Content=workspace;
            state.Interaction=new WpfSettingsInteraction(window);
            return window.ShowDialog()==true?F.DialogResult.OK:F.DialogResult.Cancel;
            }finally{
                closed=true;state.Interaction=null;
                detach.Dispose();
                boundViews.Clear();validate.Clear();refreshWorksets=null;rebuildWorksets=null;
                modelRows=null;invokeButton=null;worksetState=null;categoryState=null;
            }
        }
        void Bind(W.FrameworkElement view,W.DependencyProperty property,object source,string name,bool twoWay=false)
        {
            if(boundViews.Add(view))detach.Add(()=>System.Windows.Data.BindingOperations.ClearAllBindings(view));
            view.SetBinding(property,new System.Windows.Data.Binding(name){Source=source,Mode=twoWay?System.Windows.Data.BindingMode.TwoWay:System.Windows.Data.BindingMode.OneWay,UpdateSourceTrigger=System.Windows.Data.UpdateSourceTrigger.PropertyChanged});
        }
        void RenderChildren(SettingsNode source,C.Panel target)
        {
            foreach(var control in source.Controls.Cast<SettingsNode>().OrderBy(c=>c.Top/8).ThenBy(c=>c.Left))
            {
                var element=Render(control);
                if(element==null)continue;
                element.Margin=new W.Thickness(0,2,0,6);
                target.Children.Add(element);
            }
        }
        W.FrameworkElement Render(SettingsNode c)
        {
            W.FrameworkElement view;
            if(c is SettingsLabel label)
            {
                var labelView=new C.TextBlock{Foreground=p.Text2,TextWrapping=W.TextWrapping.Wrap};
                Bind(labelView,C.TextBlock.TextProperty,label,nameof(SettingsNode.Text));view=labelView;
            }
            else if(c.Tag is ChoiceState combo)
            {
                if(!combo.Editable)
                {
                    var selector=new WFAS.UI.FluentInlineSelector(WFAS.UI.PanePalette.Make(FluentTheme.RevitDark()));
                    string[] last=null;long renderedRevision=-1;
                    bool pending=false;
                    System.Windows.Threading.DispatcherOperation scheduled=null;
                    Action update=()=>{
                        pending=false;scheduled=null;
                        if(closed)return;
                        var values=combo.Items.Select(x=>x?.ToString()??"").ToArray();
                        if(last==null||!last.SequenceEqual(values))
                        {selector.SetItems(values,combo.SelectedIndex);last=values;}
                        else if(selector.SelectedIndex!=combo.SelectedIndex)
                            selector.Select(combo.SelectedIndex);
                        renderedRevision=combo.Revision;
                    };
                    Action schedule=()=>{
                        if(pending||closed)return;
                        pending=true;
                        scheduled=selector.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.DataBind,update);
                    };
                    EventHandler itemsChanged=(s,e)=>schedule();
                    System.ComponentModel.PropertyChangedEventHandler selectionChanged=(s,e)=>{if(e.PropertyName==nameof(ChoiceState.SelectedIndex))schedule();};
                    combo.ItemsChanged+=itemsChanged;
                    combo.PropertyChanged+=selectionChanged;
                    detach.Add(()=>combo.ItemsChanged-=itemsChanged);
                    detach.Add(()=>combo.PropertyChanged-=selectionChanged);
                    detach.Add(()=>scheduled?.Abort());
                    update();
                    Action<int> onSelection=i=>Change(()=>{
                        if(!pending&&combo.CanSelectFrom(renderedRevision,i))combo.SelectedIndex=i;
                        else {scheduled?.Abort();update();}
                    });
                    selector.SelectionChanged+=onSelection;
                    detach.Add(()=>selector.SelectionChanged-=onSelection);
                    view=selector;
                }
                else
                {
                    var box=TextField(combo.Text);
                    Bind(box,C.TextBox.TextProperty,combo,nameof(ChoiceState.Text),true);
                    view=box;
                }
                Bind(view,W.UIElement.IsEnabledProperty,combo,nameof(ChoiceState.Enabled));
                return view;
            }
            else if(c.Tag is WFAS.UI.NumericSetting number)
            {
                var box=TextField(number.Value.ToString(CultureInfo.CurrentCulture));
                box.ToolTip=(number.Hint??"")+" "+number.Minimum+" — "+number.Maximum;
                var input=new WFAS.Mvvm.NumericInput(number.Value,number.Minimum,number.Maximum,CultureInfo.CurrentCulture,v=>number.Value=v);
                System.ComponentModel.PropertyChangedEventHandler numericChanged=(s,e)=>{if(e.PropertyName==nameof(WFAS.Mvvm.NumericInput.IsValid))box.BorderBrush=input.IsValid?p.Border:p.Red;};
                input.PropertyChanged+=numericChanged;detach.Add(()=>input.PropertyChanged-=numericChanged);
                Bind(box,C.TextBox.TextProperty,input,nameof(WFAS.Mvvm.NumericInput.Text),true);
                validate.Add(()=>!number.Enabled||input.IsValid);
                Bind(box,W.UIElement.IsEnabledProperty,number,nameof(WFAS.UI.NumericSetting.Enabled));
                return box;
            }
            else if(c is SettingsText text)
            {
                var box=TextField(text.Text);
                Bind(box,C.TextBox.TextProperty,text,nameof(SettingsNode.Text),true);
                view=box;
            }
            else if(c is SettingsToggle check && !(c is SettingsRadio))
            {
                var b=Check(check.Text,check.Checked);
                Bind(b,C.Primitives.ToggleButton.IsCheckedProperty,check,nameof(SettingsToggle.Checked),true);
                view=b;
            }
            else if(c is SettingsRadio radio)
            {
                var b=new C.RadioButton{Content=new C.TextBlock{Text=radio.Text,TextWrapping=W.TextWrapping.Wrap},Foreground=p.Text};
                Bind(b,C.Primitives.ToggleButton.IsCheckedProperty,radio,nameof(SettingsToggle.Checked));
                b.Click+=(s,e)=>Change(()=>radio.Checked=true);
                view=b;
            }
            else if(c is SettingsButton button)
            {
                var b=new PaneButton(button.Text,p){Focusable=true,MinHeight=30};
                var command=new WFAS.Mvvm.RelayCommand(()=>Change(()=>{
                    invokeButton(button);
                    if(button.Action==SettingsAction.RefreshWorksets)rebuildWorksets?.Invoke();
                    else if(button.Action==SettingsAction.SelectAllWorksets||button.Action==SettingsAction.ClearWorksets)refreshWorksets?.Invoke();
                }),()=>button.Enabled&&!closed);
                b.Click+=()=>command.Execute(null);
                b.KeyDown+=(o,e)=>{if(e.Key==System.Windows.Input.Key.Enter||e.Key==System.Windows.Input.Key.Space){e.Handled=true;command.Execute(null);}};
                Action updateButton=()=>{b.Text=button.Text;if(!button.BackColor.IsEmpty)b.Background=PanePalette.BrushOf(button.BackColor);};
                System.ComponentModel.PropertyChangedEventHandler buttonChanged=(s,e)=>{if(!closed&&(e.PropertyName==nameof(SettingsNode.Text)||e.PropertyName==nameof(SettingsNode.BackColor)))updateButton();};
                button.PropertyChanged+=buttonChanged;
                detach.Add(()=>button.PropertyChanged-=buttonChanged);
                updateButton();
                view=b;
            }
            else if(c is SettingsPanel container)
            {var panel=new C.StackPanel();RenderChildren(container,panel);view=panel;}
            else throw new NotSupportedException("Unsupported settings control: "+c.GetType().Name);
            Bind(view,W.FrameworkElement.ToolTipProperty,c,nameof(SettingsNode.Hint));
            Bind(view,W.UIElement.IsEnabledProperty,c,nameof(SettingsNode.Enabled));
            return view;
        }
        IEnumerable<WFAS.UI.FluentModelRow> modelRows;
        int modelGroupIndex;
        Action<SettingsButton> invokeButton;
        WFAS.UI.WorksetSelectionState worksetState;
        int worksetGroupIndex;
        Action rebuildWorksets,refreshWorksets;
        CategorySelectionState categoryState;
        int categoryGroupIndex;
        C.TextBox TextField(string text)=>new C.TextBox{Text=text??"",Background=p.Ctl,Foreground=p.Text,BorderBrush=p.Border,CaretBrush=p.Text,Padding=new W.Thickness(7,4,7,4),MinHeight=30};
        C.CheckBox Check(string text,bool value)=>new C.CheckBox{Content=new C.TextBlock{Text=text,TextWrapping=W.TextWrapping.Wrap},IsChecked=value,Foreground=p.Text,Margin=new W.Thickness(0,3,0,3)};
    }
}
