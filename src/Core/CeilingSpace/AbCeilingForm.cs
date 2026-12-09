using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using DB = Autodesk.Revit.DB;

namespace PBCord
{
    /// <summary>Окно проверки запотолочного пространства: потолки из связи, элементы над и под ними.</summary>
    public class AbCeilingViewModel : SettingsLayout
    {
        public bool UseAvf => false;
        class CatItem { public long Id; public string Name; public int Count; public override string ToString() => $"{Name}  ({Count})"; }

        readonly DB.Document _doc;
        readonly DialogModelMetadata _metadata = new DialogModelMetadata();
        readonly List<AbSource> _sources;          // [0] — основная модель
        readonly List<DB.TextNoteType> _textTypes;
        readonly List<HlPattern> _patterns;

        SettingsToggle _cbHatchElements;
        ChoiceState _cmbCeilLink, _cmbCeilCat, _cmbCeilWs, _cmbText, _cmbPattern, _cmbLabelMode, _cmbHeightFrom, _cmbFloorWs, _cmbFloorLink, _cmbFloorCat, _cmbRoomLink,
            _cmbKrLink, _cmbKrCat, _cmbKrWs;
        WFAS.UI.NumericSetting _nGap, _nCluster, _nDedupe, _nVertDeg;
        readonly CategorySelectionState _lbCats = new CategorySelectionState();
        readonly WFAS.UI.WorksetSelectionState _lbWs = new WFAS.UI.WorksetSelectionState();
        SettingsText _tbMask;
        SettingsButton _btnCeilColor, _btnCeilLevels, _btnRoomGroups;
        SettingsToggle _cbExcludeFloor, _cbUseRooms, _cbLabelArFloor, _cbNearestArFloor, _cbLabelCeilingGap, _cbLabelKrSlab;
        readonly HashSet<string> _roomNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        readonly DialogMemo<DB.Document,List<(string name,int count)>> _rooms = new DialogMemo<DB.Document,List<(string,int)>>();
        SettingsToggle _cbBelow, _cbAbove, _cbPaint, _cbPaintCeil, _cbDelete, _cbSkipVert, _cbVisible, _cbSpread, _cbLight;
        SettingsRadio _rbWholeView, _rbArea;
        readonly HashSet<string> _ceilLevelSel = new HashSet<string>();
        byte _cr = 150, _cg = 150, _cb = 150;

        public AbOptions Options { get; private set; }
        public List<AbSource> Sources => _sources;
        public AbSource CeilSource { get; private set; }

        public AbCeilingViewModel(DB.Document doc)
        {
            _doc = doc;
            _textTypes = SystemLegendService.TextTypes(doc);
            _patterns = HighlightService.Patterns(doc);
            var ls = LinkSettings.Load();
            _sources = new List<AbSource>
            {
                new AbSource { Key = ModelSource.HostKey, Name = "Основная модель — " + doc.Title, IsHost = true, Doc = doc,
                               Group = ls.AutoGroup(doc.Title) == LinkSettings.NoGroup ? "" : ls.AutoGroup(doc.Title),
                               Transforms = new List<DB.Transform> { DB.Transform.Identity } }
            };
            foreach (var li in LinkService.ReadLinks(doc, ls).Where(l => l.Loaded))
            {
                var d = li.Instances.Select(i => i.GetLinkDocument()).FirstOrDefault(x => x != null);
                _sources.Add(new AbSource
                {
                    Key = li.TypeName, Name = li.TypeName, Doc = d, Group = li.Group == LinkSettings.NoGroup ? "" : li.Group,
                    Transforms = li.Instances.Where(i => i.GetLinkDocument() != null).Select(i => i.GetTotalTransform()).ToList(),
                    InstanceIds = li.Instances.Where(i => i.GetLinkDocument() != null).Select(i => i.Id).ToList()
                });
            }
            var palette = CheckSettings.DefaultDisciplines();
            foreach (var s in _sources)
            {
                var p = palette.FirstOrDefault(x => x.Name == s.Group);
                (s.R, s.G, s.B) = p != null ? (p.R, p.G, p.B) : ((byte)255, (byte)128, (byte)0);
            }
            BuildUi();
            LoadSettings();

        }

        // ============================================================ интерфейс

        void BuildUi()
        {
            Text = "Проверка ВИС в запотолочном пространстве — " + VersionInfo.Full;







            // --- 1. потолки
            var g1 = Group("1. Потолки: что считать потолком", 8, 6, 640, 116);
            Lbl(g1, "Связь:", 10, 16, 50);
            _cmbCeilLink = Combo(g1, 62, 22, 208);
            foreach (var s in _sources.Skip(1)) _cmbCeilLink.Items.Add(s.Name);
            Lbl(g1, "Категория:", 10, 32, 76);
            _cmbCeilCat = Combo(g1, 10, 40, 272);
            Lbl(g1, "Рабочий набор:", 10, 64, 100);
            _cmbCeilWs = Combo(g1, 10, 72, 340);
            _btnCeilLevels = new SettingsButton { Action = SettingsAction.PickLevels, Left = 10, Top = 56, Width = 164, Height = 26, Text = "Уровни: все…" };

            g1.Controls.Add(_btnCeilLevels);
            _cmbCeilLink.SelectedIndexChanged += (o, e) => LoadCeilCategories();
            _cmbCeilCat.SelectedIndexChanged += (o, e) => LoadCeilWorksets(null);

            // --- 2. что отмечать
            var g2 = Group("2. Что отмечать", 656, 6, 336, 150);
            _cbBelow = new SettingsToggle { Text = "Элементы под потолком", Left = 10, Top = 22, Width = 316, Checked = true };
            _cbAbove = new SettingsToggle { Text = "Зазор над потолком, мм:", Left = 10, Top = 48, Width = 240 };
            _nGap = new WFAS.UI.NumericSetting { Minimum = 0, Maximum = 2000, Increment = 10, Value = 50 };
            var _nGapSlot = new SettingsPanel { Left=10, Top=56, Width=72, Tag=_nGap };
            g2.Controls.AddRange(new SettingsNode[] { _cbBelow, _cbAbove, _nGapSlot });
            _nGap.Hint = "Высота зоны контроля вверх от верхней грани потолка. Подсвечивается только фактическая часть элемента, попавшая в эту зону. " +
                                           "0 — верхняя зона отключена; проверяются пересечения с потолком и части ниже его нижней грани.";
            _nGap.Enabled = false;
            _cbAbove.CheckedChanged += (o, e) => _nGap.Enabled = _cbAbove.Checked;
            g2.Controls.Add(new SettingsLabel
            {
                Left = 10, Top = 78, Width = 316, Height = 62, ForeColor = SystemColors.GrayText,
                Text = "Подсвечивается только часть элемента внутри проекции смоделированного потолка. " +
                       "За его контуром заливки и марки не создаются."
            });

            // --- 3. источники
            var g3 = Group("3. Элементы: что проверяем и их цвет", 8, 164, 640, 266);
            _cbVisible = new SettingsToggle
            {
                Text = "Только элементы, видимые на этом виде (фильтры, категории, скрытые элементы, режим связей)",
                Left = 10, Top = 232, Width = 620, Checked = true
            };
            g3.Controls.Add(_cbVisible);

            var g4 = Group("Категории элементов", 656, 164, 336, 266);

            foreach (var c in CategoryCatalog.CeilingMep) _lbCats.Add(c.Name, c.Default);

            _cbSkipVert = new SettingsToggle { Text = "Без вертикальных: наклон более, °", Left = 10, Top = 228, Width = 240 };
            _nVertDeg = new WFAS.UI.NumericSetting { Minimum = 5, Maximum = 89, Value = 45 };
            var _nVertDegSlot = new SettingsPanel { Left=254, Top=226, Width=72, Tag=_nVertDeg };
            g4.Controls.AddRange(new SettingsNode[] { _cbSkipVert, _nVertDegSlot });
            _cbSkipVert.CheckedChanged += (o, e) => _nVertDeg.Enabled = _cbSkipVert.Checked;

            // --- 4. рабочие наборы
            var g5 = Group("4. Рабочие наборы проверяемых элементов", 8, 438, 480, 180);

            var all = new SettingsButton { Action = SettingsAction.SelectAllWorksets, Text = "Все", Left = 10, Top = 146, Width = 70, Height = 26 };
            var none = new SettingsButton { Action = SettingsAction.ClearWorksets, Text = "Снять", Left = 86, Top = 146, Width = 70, Height = 26 };


            g5.Controls.AddRange(new SettingsNode[] { all, none });

            // --- 5. марки
            var g6 = Group("5. Марки и отображение", 496, 438, 496, 180);
            Lbl(g6, "Подпись:", 10, 26, 100);
            _tbMask = new SettingsText { Left = 112, Top = 22, Width = 170, Text = "{models} — {h} м" };
            g6.Controls.Add(_tbMask);
            g6.Controls.Add(new SettingsLabel { Left = 288, Top = 26, Width = 200, ForeColor = SystemColors.GrayText, Text = "{models} {h} {cat} {id}" });
            Lbl(g6, "Текст:", 10, 58, 100);
            _cmbText = Combo(g6, 112, 54, 374);
            foreach (var t in _textTypes) _cmbText.Items.Add($"{t.Name}  ({SystemLegendService.TextSizeMm(t):0.##} мм)");
            Lbl(g6, "Марки:", 10, 90, 100);
            _cmbLabelMode = Combo(g6, 112, 86, 160);
            _cmbLabelMode.Items.AddRange(new object[] { "общая на группу", "по разделам", "по элементам" });
            _cmbLabelMode.SelectedIndex = 0;
            g6.Controls.Add(new SettingsLabel { Left = 282, Top = 90, Width = 74, Text = "группа, мм:" });
            _nCluster = new WFAS.UI.NumericSetting { Minimum = 0, Maximum = 100000, Increment = 500, Value = 2000 };
            var _nClusterSlot = new SettingsPanel { Left=358, Top=86, Width=64, Tag=_nCluster };
            _nCluster.Hint = "Участки элементов ближе этого расстояния подписываются вместе; 0 — одна марка на потолок.";
            g6.Controls.Add(_nClusterSlot);
            g6.Controls.Add(new SettingsLabel { Left = 10, Top = 122, Width = 200, Text = "Не повторять марки ближе, мм:" });
            _nDedupe = new WFAS.UI.NumericSetting { Minimum = 0, Maximum = 100000, Increment = 500, Value = 5000 };
            var _nDedupeSlot = new SettingsPanel { Left=214, Top=118, Width=74, Tag=_nDedupe };
            g6.Controls.Add(_nDedupeSlot);
            _cbSpread = new SettingsToggle { Text = "Раздвигать марки", Left = 300, Top = 119, Width = 186, Checked = true };
            g6.Controls.Add(_cbSpread);
            _cbLight = new SettingsToggle { Text = "Облегчённая графика для печати и DWG", Left = 10, Top = 150, Width = 320, Checked = true };
            g6.Controls.Add(_cbLight);

            // --- 6. потолок на плане и отметки
            var g7 = Group("6. Потолок на плане, отметки элементов", 8, 626, 984, 116);
            Lbl(g7, "Цвет потолка / штриховка:", 10, 26, 160);
            _btnCeilColor = new SettingsButton { Action = SettingsAction.PickColor, Left = 174, Top = 21, Width = 90, Height = 26 };

            _cmbPattern = Combo(g7, 270, 22, 220);
            foreach (var p in _patterns) _cmbPattern.Items.Add(p.ToString());
            _cbHatchElements = new SettingsToggle { Text = "Штриховка элементов (выбранный узор)", Left = 10, Top = 112, Width = 390, Height = 24 };
            g7.Controls.Add(_cbHatchElements);
            g7.Height = Math.Max(g7.Height, _cbHatchElements.Bottom + 10);
            g7.Controls.Add(_btnCeilColor);
            _cbPaintCeil = new SettingsToggle { Text = "Закрашивать потолок", Left = 500, Top = 24, Width = 170, Checked = true };
            _cbPaint = new SettingsToggle { Text = "Подкрашивать участки цветами моделей", Left = 674, Top = 24, Width = 300, Checked = true };
            g7.Controls.AddRange(new SettingsNode[] { _cbPaintCeil, _cbPaint });
            Lbl(g7, "Отметка элементов:", 10, 60, 130);
            _cmbHeightFrom = Combo(g7, 142, 56, 420);
            _cmbHeightFrom.Items.AddRange(new object[] { "от уровня", "от перекрытия АР под элементом (нет перекрытия — от уровня)", "только от перекрытия АР (нет перекрытия — «?»)" });
            _cmbHeightFrom.SelectedIndex = 0;
            _cbDelete = new SettingsToggle { Text = "Удалить прежние метки", Left = 500, Top = 112, Width = 200, Checked = true };
            g7.Controls.AddRange(new SettingsNode[] { _cbDelete });

            var areaPanel = new SettingsPanel { Left = 10, Top = 84, Width = 660, Height = 24 };
            areaPanel.Controls.Add(new SettingsLabel { Text = "Область проверки:", Left = 0, Top = 4, Width = 110 });
            _rbWholeView = new SettingsRadio { Text = "весь вид", Left = 112, Top = 2, Width = 90, Checked = true };
            _rbArea = new SettingsRadio { Text = "рамкой на плане", Left = 206, Top = 2, Width = 160 };
            areaPanel.Controls.AddRange(new SettingsNode[] { _rbWholeView, _rbArea });
            g7.Controls.Add(areaPanel);
            _rbArea.Hint = "После «Проверить» выделите прямоугольник на плане: проверяются потолки, задeтые рамкой; " +
                                           "прежние метки удаляются только внутри рамки.";
            g7.Controls.Add(new SettingsLabel
            {
                Left = 700, Top = 84, Width = 274, Height = 20, ForeColor = SystemColors.GrayText,
                Text = "Марки — на текущем виде."
            });
            PaintCeilButton();

            // Independent architecture sources. In the vertical WPF presenter labels precede their controls.
            var g8 = Group("Пол АР и группы помещений", 8, 760, 984, 240);
            _cbExcludeFloor = new SettingsToggle { Text="Исключать участки ВИС внутри геометрии пола АР", Top=8, Checked=false };
            g8.Controls.Add(_cbExcludeFloor);
            Lbl(g8,"Модель пола АР",10,16,200);
            _cmbFloorLink=Combo(g8,10,24,500);
            Lbl(g8,"Категория элементов пола (в том числе семейства)",10,32,400);
            _cmbFloorCat=Combo(g8,10,40,500);
            Lbl(g8,"Рабочий набор пола",10,48,250);
            _cmbFloorWs=Combo(g8,10,56,500);
            _cbUseRooms=new SettingsToggle { Text="Проверять только выбранные группы помещений",Top=72 };
            g8.Controls.Add(_cbUseRooms);
            Lbl(g8,"Модель помещений АР",10,80,300);
            _cmbRoomLink=Combo(g8,10,88,500);
            _btnRoomGroups=new SettingsButton { Action=SettingsAction.PickRoomGroups,Text="Выбрать группы по имени…",Top=96,Left=10 };
            g8.Controls.Add(_btnRoomGroups);
            g8.Controls.Add(new SettingsLabel { Top=112,Text="В режиме помещений прежние метки сохраняются, заливка целого потолка не создаётся. При повторной проверке удалите лишние результаты инструментом редактирования." });
            _cbLabelArFloor = new SettingsToggle { Text="В выноске: высота от низа элемента до пола АР", Left=10, Top=140, Width=940 };
            g8.Controls.Add(_cbLabelArFloor);
            _cbNearestArFloor = new SettingsToggle
            {
                Text = "Экспериментально: искать ближайший пол АР под нижней геометрией элемента (без привязки к уровню)",
                Left = 10, Top = 164, Width = 940
            };
            _cbNearestArFloor.Hint = "Вместо одной точки в центре габаритов проверяются точки фактической нижней поверхности элемента. " +
                "Для каждой точки выбирается ближайшая верхняя поверхность пола АР строго под ней, независимо от уровня. " +
                "Пол вне фактической проекции элемента не учитывается.";
            g8.Controls.Add(_cbNearestArFloor);

            var g9 = Group("Дополнительные значения в текстовых выносках", 8, 1020, 984, 116);
            _cbLabelCeilingGap = new SettingsToggle { Text="Зазор от верхней грани потолка до нижней грани элемента", Left=10, Top=8, Width=950, Checked=true };
            _cbLabelKrSlab = new SettingsToggle { Text="Высота от низа элемента до низа плиты перекрытия КР над ним", Left=10, Top=32, Width=950 };
            g9.Controls.AddRange(new SettingsNode[] { _cbLabelCeilingGap, _cbLabelKrSlab });
            Lbl(g9,"Модель КР:",10,64,100);
            _cmbKrLink=Combo(g9,10,72,270);
            Lbl(g9,"Категория плит:",300,64,120);
            _cmbKrCat=Combo(g9,300,72,280);
            Lbl(g9,"Рабочий набор:",600,64,130);
            _cmbKrWs=Combo(g9,600,72,360);

            foreach(var s in _sources.Skip(1))
            {
                _cmbFloorLink.Items.Add(s.Name); _cmbRoomLink.Items.Add(s.Name); _cmbKrLink.Items.Add(s.Name);
            }
            _cmbFloorLink.SelectedIndexChanged+=(o,e)=>LoadFloorCategories(0,null);
            _cmbFloorCat.SelectedIndexChanged+=(o,e)=>{LoadFloorWorksets(null);UpdateScopeControls();};
            _cmbRoomLink.SelectedIndexChanged+=(o,e)=>{_roomNames.Clear();UpdateRoomButton();UpdateScopeControls();};
            _cmbKrLink.SelectedIndexChanged+=(o,e)=>LoadKrCategories(0,null);
            _cmbKrCat.SelectedIndexChanged+=(o,e)=>{LoadKrWorksets(null);UpdateKrControls();};
            _cbUseRooms.CheckedChanged+=(o,e)=>UpdateScopeControls();
            _cbExcludeFloor.CheckedChanged+=(o,e)=>UpdateScopeControls();
            _cbLabelArFloor.CheckedChanged+=(o,e)=>UpdateScopeControls();
            _cbNearestArFloor.CheckedChanged+=(o,e)=>UpdateScopeControls();
            _cbLabelKrSlab.CheckedChanged+=(o,e)=>UpdateKrControls();
            _cmbHeightFrom.SelectedIndexChanged+=(o,e)=>UpdateScopeControls();
            UpdateScopeControls();

            foreach (var s in _sources)
            {
                s.Use = true;
            }
        }


        void PaintCeilButton()
        {
            _btnCeilColor.BackColor = Color.FromArgb(_cr, _cg, _cb);
            _btnCeilColor.ForeColor = (_cr * 299 + _cg * 587 + _cb * 114) / 1000 > 140 ? Color.Black : Color.White;
            _btnCeilColor.Text = $"{_cr},{_cg},{_cb}";
        }

        // ============================================================ потолки

        AbSource CeilSourceSel => _cmbCeilLink.SelectedIndex >= 0 ? _sources[_cmbCeilLink.SelectedIndex + 1] : null;

        const string AllWs = "<все рабочие наборы>";

        void LoadCeilCategories(string preferName = null)
        {
            _cmbCeilCat.Items.Clear();
            var t = CeilSourceSel;
            if (t?.Doc == null) { LoadCeilWorksets(null); return; }
            List<(long id,string name,int count)> list;
            Interaction?.Busy(true);
            try{list=_metadata.Categories(t.Doc);}finally{Interaction?.Busy(false);}

            foreach (var c in list) _cmbCeilCat.Items.Add(new CatItem { Id = c.id, Name = c.name, Count = c.count });
            int i = preferName != null ? list.FindIndex(c => c.name == preferName) : -1;
            if (i < 0) i = list.FindIndex(c => c.id == (long)DB.BuiltInCategory.OST_Ceilings);
            if (i < 0) i = list.FindIndex(c => c.id == (long)DB.BuiltInCategory.OST_Floors);
            if (list.Count > 0) _cmbCeilCat.SelectedIndex = Math.Max(0, i);
            LoadCeilWorksets(null);
        }

        static string WsName(ChoiceState c)
        {
            if (c.SelectedIndex <= 0) return "";
            string it = (string)c.SelectedItem;
            int p = it.LastIndexOf("  (", StringComparison.Ordinal);
            return p > 0 ? it.Substring(0, p) : it;
        }

        void LoadCeilWorksets(string prefer)
        {
            string keep = prefer ?? (_cmbCeilWs.SelectedItem as string);
            _cmbCeilWs.Items.Clear();
            _cmbCeilWs.Items.Add(AllWs);
            if (CeilSourceSel?.Doc != null && _cmbCeilCat.SelectedItem is CatItem cat)
                foreach (var (name, count) in _metadata.TargetWorksets(CeilSourceSel.Doc, cat.Id))
                    _cmbCeilWs.Items.Add($"{name}  ({count})");
            int i = -1;
            if (!string.IsNullOrEmpty(keep))
                for (int k = 1; k < _cmbCeilWs.Items.Count; k++)
                {
                    string it = (string)_cmbCeilWs.Items[k];
                    if (it == keep || it.StartsWith(keep + "  (")) { i = k; break; }
                }
            _cmbCeilWs.SelectedIndex = Math.Max(0, i);
        }

        AbSource SourceOf(ChoiceState choice)=>choice.SelectedIndex>=0?_sources[choice.SelectedIndex+1]:null;
        AbSource FloorSourceSel=>SourceOf(_cmbFloorLink);
        AbSource RoomSourceSel=>SourceOf(_cmbRoomLink);
        AbSource KrSourceSel=>SourceOf(_cmbKrLink);
        void LoadFloorCategories(long preferred,string workset)
        {
            _cmbFloorCat.Items.Clear();
            if(FloorSourceSel?.Doc!=null)
            {
                var list=_metadata.Categories(FloorSourceSel.Doc);
                foreach(var c in list)_cmbFloorCat.Items.Add(new CatItem{Id=c.id,Name=c.name,Count=c.count});
                int i=preferred==0?-1:list.FindIndex(c=>c.id==preferred);
                if(i<0)i=list.FindIndex(c=>c.id==(long)DB.BuiltInCategory.OST_Floors);
                _cmbFloorCat.SelectedIndex=i;
            }
            LoadFloorWorksets(workset);
            UpdateScopeControls();
        }
        void LoadFloorWorksets(string preferred)
        {
            _cmbFloorWs.Items.Clear();_cmbFloorWs.Items.Add(AllWs);
            if(FloorSourceSel?.Doc!=null&&_cmbFloorCat.SelectedItem is CatItem cat)
                foreach(var (name,count) in _metadata.TargetWorksets(FloorSourceSel.Doc,cat.Id))
                    if(!string.IsNullOrEmpty(name))_cmbFloorWs.Items.Add($"{name}  ({count})");
            int preferredIndex=string.IsNullOrEmpty(preferred)?0:_cmbFloorWs.Items.FindIndex(x=>x.ToString().StartsWith(preferred+"  (",StringComparison.OrdinalIgnoreCase));
            _cmbFloorWs.SelectedIndex=FloorScopeRules.ResolveWorksetIndex(preferredIndex,_cmbFloorWs.Items.Count);
        }
        List<(string name,int count)> RoomGroups()=>RoomSourceSel?.Doc==null?new List<(string,int)>():
            _rooms.Get(RoomSourceSel.Doc,()=>AbCeilingService.RoomNameGroups(RoomSourceSel.Doc));
        void UpdateRoomButton()=>_btnRoomGroups.Text=_roomNames.Count==0?"Выбрать группы по имени…":$"Выбрано групп: {_roomNames.Count}…";
        void PickRoomGroups()
        {
            var groups=RoomGroups();
            if(groups.Count==0){Warn("В выбранной модели нет размещённых помещений с именем.");return;}
            var selected=Interaction?.PickRoomGroups(groups,_roomNames);
            if(selected==null)return;
            _roomNames.Clear();_roomNames.UnionWith(selected);UpdateRoomButton();
        }
        void LoadKrCategories(long preferred,string workset)
        {
            _cmbKrCat.Items.Clear();
            if(KrSourceSel?.Doc!=null)
            {
                var list=_metadata.Categories(KrSourceSel.Doc);
                foreach(var c in list)_cmbKrCat.Items.Add(new CatItem{Id=c.id,Name=c.name,Count=c.count});
                int i=preferred==0?-1:list.FindIndex(c=>c.id==preferred);
                if(i<0)i=list.FindIndex(c=>c.id==(long)DB.BuiltInCategory.OST_Floors);
                _cmbKrCat.SelectedIndex=i;
            }
            LoadKrWorksets(workset);
            UpdateKrControls();
        }
        void LoadKrWorksets(string preferred)
        {
            _cmbKrWs.Items.Clear();_cmbKrWs.Items.Add(AllWs);
            if(KrSourceSel?.Doc!=null&&_cmbKrCat.SelectedItem is CatItem cat)
                foreach(var (name,count) in _metadata.TargetWorksets(KrSourceSel.Doc,cat.Id))
                    if(!string.IsNullOrEmpty(name))_cmbKrWs.Items.Add($"{name}  ({count})");
            int preferredIndex=string.IsNullOrEmpty(preferred)?0:_cmbKrWs.Items.FindIndex(x=>x.ToString().StartsWith(preferred+"  (",StringComparison.OrdinalIgnoreCase));
            _cmbKrWs.SelectedIndex=FloorScopeRules.ResolveWorksetIndex(preferredIndex,_cmbKrWs.Items.Count);
        }
        void UpdateScopeControls()
        {
            bool floorMeasurement = _cmbHeightFrom.SelectedIndex > 0 || _cbLabelArFloor.Checked;
            bool floor=_cbExcludeFloor.Checked||floorMeasurement;
            _cbNearestArFloor.Enabled = floorMeasurement;
            _cmbFloorLink.Enabled=floor;_cmbFloorCat.Enabled=floor&&FloorSourceSel?.Doc!=null;
            _cmbFloorWs.Enabled=_cmbFloorCat.Enabled&&_cmbFloorCat.SelectedIndex>=0;
            _cmbRoomLink.Enabled=_cbUseRooms.Checked;_btnRoomGroups.Enabled=_cbUseRooms.Checked&&RoomSourceSel?.Doc!=null;
            UpdateKrControls();
        }
        void UpdateKrControls()
        {
            bool enabled=_cbLabelKrSlab.Checked;
            _cmbKrLink.Enabled=enabled;
            _cmbKrCat.Enabled=enabled&&KrSourceSel?.Doc!=null;
            _cmbKrWs.Enabled=_cmbKrCat.Enabled&&_cmbKrCat.SelectedIndex>=0;
        }

        void UpdateCeilLevelsButton() =>
            _btnCeilLevels.Text = _ceilLevelSel.Count == 0 ? "Уровни: все…" : $"Уровней: {_ceilLevelSel.Count}…";

        void PickCeilingLevels()
        {
            var levels = AbCeilingService.LevelList(CeilSourceSel?.Doc);
            if (levels.Count == 0) { WarnMessage("В выбранной связи нет уровней."); return; }
            var picked=Interaction?.PickLevels("Уровни потолков","Проверяются только потолки отмеченных уровней. Ничего не отмечено — все уровни.",levels,_ceilLevelSel);
            if(picked==null)return;
            _ceilLevelSel.Clear();
            if(picked.Count!=levels.Count) _ceilLevelSel.UnionWith(picked);
            UpdateCeilLevelsButton();
        }

        // ============================================================ рабочие наборы элементов

        void LoadWorksets(HashSet<string> excluded, bool legacy=false)
        {
            _lbWs.Load(_sources.Select(s => (s.Key, s.Name, (IEnumerable<string>)_metadata.WorksetNames(s.Doc))), excluded, legacy);
        }

        // ============================================================ готово

        internal void RecordMetadata(WFAS.Diagnostics.RunDiagnostics diagnostics)=>_metadata.Record(diagnostics);
        internal void ClearMetadata(){_metadata.Clear();_rooms.Clear();}

        internal SettingsDialogDefinition DescribeDialog()
        {
            return new SettingsDialogDefinition("Проверка ВИС в запотолочном пространстве","Потолки • инженерные модели • отметки",new[] {new[] {0,1,7},new[] {2,3,4},new[] {5,6,8}},TryAccept,
                button=>{
                    if(button.Action==SettingsAction.PickColor)
                    {
                        var chosen=Interaction?.PickColor(Color.FromArgb(_cr,_cg,_cb));
                        if(chosen.HasValue){_cr=chosen.Value.R;_cg=chosen.Value.G;_cb=chosen.Value.B;PaintCeilButton();}
                    }
                    else if(button.Action==SettingsAction.PickLevels) PickCeilingLevels();
                    else if(button.Action==SettingsAction.PickRoomGroups) PickRoomGroups();
                    else if(button.Action==SettingsAction.SelectAllWorksets) _lbWs.SetAll(true);
                    else if(button.Action==SettingsAction.ClearWorksets) _lbWs.SetAll(false);
                    else if(button.Action==SettingsAction.RefreshWorksets) { _metadata.Clear(); LoadWorksets(null); }
                },
                _sources.Select(source=>new WFAS.UI.FluentModelRow{Name=source.Name,GetUse=()=>source.Use,SetUse=v=>source.Use=v,GetGroup=()=>source.Group,SetGroup=v=>source.Group=v,GetColor=()=>Color.FromArgb(source.R,source.G,source.B),SetColor=v=>{source.R=v.R;source.G=v.G;source.B=v.B;}}),2,_lbWs,4,_lbCats,3,"above_ceiling.ini",new[]{"CeilLink","CeilCat"});
        }

        bool TryAccept()
        {
            if (CeilSourceSel == null || !(_cmbCeilCat.SelectedItem is CatItem cat))
            { Warn("Выберите связь и категорию потолков."); return false; }
            if (!_cbBelow.Checked && !_cbAbove.Checked)
            { Warn("Отметьте, что искать: элементы под потолком и/или над потолком."); return false; }
            foreach(var s in _sources)s.Group=(s.Group??"").Trim();
            if (!_sources.Any(s => s.Use)) { Warn("Отметьте модели с проверяемыми элементами."); return false; }
            var cats = CategoryCatalog.CeilingMep.Where((c, i) => _lbCats.GetItemChecked(i)).Select(c => c.Cat).ToList();
            if (cats.Count == 0) { Warn("Отметьте категории элементов."); return false; }
            if (_cmbText.SelectedIndex < 0) { Warn("Выберите тип текста для марок."); return false; }

            bool floorConfigured=FloorScopeRules.IsConfigured(FloorSourceSel?.Doc!=null,_cmbFloorCat.SelectedItem is CatItem,_cmbFloorWs.SelectedIndex>=0);
            bool floorRequired=FloorScopeRules.RequiresFloorConfiguration(_cmbHeightFrom.SelectedIndex)||_cbLabelArFloor.Checked;
            if(floorRequired&&!floorConfigured)
            {Warn("Для высоты от пола АР выберите модель пола, категорию и рабочий набор либо отключите соответствующую настройку.");return false;}
            bool krConfigured=FloorScopeRules.IsConfigured(KrSourceSel?.Doc!=null,_cmbKrCat.SelectedItem is CatItem,_cmbKrWs.SelectedIndex>=0);
            if(_cbLabelKrSlab.Checked&&!krConfigured)
            {Warn("Для высоты до плиты КР выберите модель, категорию плит и рабочий набор либо отключите эту настройку.");return false;}
            if(FloorScopeRules.ShouldDisableOptionalExclusion(_cbExcludeFloor.Checked,_cmbHeightFrom.SelectedIndex,floorConfigured))
            {
                _cbExcludeFloor.Checked=false;
                UpdateScopeControls();
                Warn("Настройки пола АР не найдены. Исключение геометрии пола отключено, проверка продолжится без него. Чтобы использовать исключение пола, выберите модель, категорию и рабочий набор в разделе «Пол АР и группы помещений».");
            }
            if(_cbExcludeFloor.Checked&&RoomNameGroups.FloorMayIncludeCeiling(FloorSourceSel.Key,((_cmbFloorCat.SelectedItem as CatItem).Id),WsName(_cmbFloorWs),
                CeilSourceSel.Key,cat.Id,WsName(_cmbCeilWs)))
            {Warn("Пол и потолок выбраны из одной категории и пересекающихся рабочих наборов. Укажите отдельный рабочий набор пола или другую категорию/модель, чтобы не исключить сам потолок.");return false;}
            if(_cbUseRooms.Checked&&(RoomSourceSel?.Doc==null||_roomNames.Count==0||
                !RoomNameGroups.ContainsAll(RoomGroups().Select(g=>g.name),_roomNames)))
            {Warn("Выберите модель помещений и хотя бы одну актуальную группу по имени.");return false;}
            CeilSource = CeilSourceSel;
            Options = new AbOptions
            {
                CeilingLink = CeilSource.Key, CeilingCategoryId = cat.Id, CeilingCategoryName = cat.Name,
                CeilingWorkset = WsName(_cmbCeilWs),
                CeilingLevels = new HashSet<string>(_ceilLevelSel),
                ShowBelow = _cbBelow.Checked, ShowAbove = _cbAbove.Checked, GapMm = (double)_nGap.Value,
                Categories = cats,
                ExcludedWorksets = _lbWs.Excluded(),
                SkipVertical = _cbSkipVert.Checked, VerticalDeg = (double)_nVertDeg.Value,
                VisibleOnly = _cbVisible.Checked,
                LabelMask = _tbMask.Text.Trim(), TextTypeId = _textTypes[_cmbText.SelectedIndex].Id,
                PaintElements = _cbPaint.Checked, PaintCeiling = _cbPaintCeil.Checked, DeleteOld = _cbDelete.Checked,
                CeilR = _cr, CeilG = _cg, CeilB = _cb,
                CeilPattern = _cmbPattern.SelectedIndex >= 0 && !_patterns[_cmbPattern.SelectedIndex].Solid ? _patterns[_cmbPattern.SelectedIndex].Name : "",
                LabelMode = Math.Max(0, _cmbLabelMode.SelectedIndex),
                ClusterMm = (double)_nCluster.Value, DedupeMm = (double)_nDedupe.Value,
                SpreadLabels = _cbSpread.Checked, LightGraphics = _cbLight.Checked, HatchElements = _cbHatchElements.Checked,
                HeightFrom = Math.Max(0, _cmbHeightFrom.SelectedIndex), FloorWorkset = WsName(_cmbFloorWs),
                FloorLink=FloorSourceSel?.Key??"", FloorCategoryId=(_cmbFloorCat.SelectedItem as CatItem)?.Id??0,
                LabelArFloorHeight=_cbLabelArFloor.Checked, UseNearestArFloor=_cbNearestArFloor.Checked,
                LabelCeilingGap=_cbLabelCeilingGap.Checked, LabelKrSlabHeight=_cbLabelKrSlab.Checked,
                KrLink=KrSourceSel?.Key??"", KrCategoryId=(_cmbKrCat.SelectedItem as CatItem)?.Id??0, KrWorkset=WsName(_cmbKrWs),
                ExcludeFloorGeometry=_cbExcludeFloor.Checked, UseRoomFilter=_cbUseRooms.Checked,
                RoomLink=RoomSourceSel?.Key??"",RoomNames=new HashSet<string>(_roomNames,StringComparer.OrdinalIgnoreCase),
                AreaMode = _rbArea.Checked
            };
            SaveSettings(cat.Name);
            return true;
        }

        // ============================================================ настройки

        string settingsSnapshot;
        bool settingsLoaded;
        static string FilePath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                                               "PBCord", "above_ceiling.ini");

        readonly Dictionary<string,string[]> savedSources=new Dictionary<string,string[]>();
        void LoadSettings()
        {
            var d = new Dictionary<string, string>();
            var src = savedSources;
            try
            {
                foreach (var line in LegacySettingsStore.Read(FilePath,out settingsSnapshot,"CeilLink","CeilCat"))
                    {
                        var p = line.Split('\t');
                        if (p[0] == "Src" && p.Length >= 7) src[p[1]] = p;
                        else if (p.Length >= 2) d[p[0]] = p[1];
                    }
                settingsLoaded=true;
            }
            catch (Exception ex) { System.Diagnostics.Trace.TraceWarning("PBCord settings read failed: "+ex.GetType().Name); }
            string S(string k, string def) => d.TryGetValue(k, out var v) ? v : def;

            foreach (var s in _sources)
            {
                if (!src.TryGetValue(s.Key, out var p)) continue;
                s.Use = p[2] == "1";
                if (p[3].Length > 0) s.Group = p[3];
                if (byte.TryParse(p[4], out var R) && byte.TryParse(p[5], out var G) && byte.TryParse(p[6], out var B)) { s.R = R; s.G = G; s.B = B; }
            }
            // потолки: сохранённая связь или первая связь АР
            int ti = _sources.Skip(1).ToList().FindIndex(s => s.Key == S("CeilLink", ""));
            if (ti < 0) ti = _sources.Skip(1).ToList().FindIndex(s => s.Group == "АР");
            if (_cmbCeilLink.Items.Count > 0) { _cmbCeilLink.SelectedIndex = Math.Max(0, ti); LoadCeilCategories(S("CeilCat", null)); }
            _ceilLevelSel.Clear();
            foreach (var n in S("CeilLevels", "").Split('|').Where(x => x.Length > 0)) _ceilLevelSel.Add(n);
            UpdateCeilLevelsButton();
            LoadCeilWorksets(S("CeilWs", ""));

            _cbBelow.Checked = S("Below", "1") == "1";
            _cbAbove.Checked = S("Above", "0") == "1";
            _nGap.Enabled = _cbAbove.Checked;
            if (decimal.TryParse(S("Gap", "50"), NumberStyles.Float, CultureInfo.InvariantCulture, out var gap))
                _nGap.Value = Math.Max(_nGap.Minimum, Math.Min(_nGap.Maximum, gap));

            var catsSaved = S("Cats", null);
            if (catsSaved != null)
            {
                var set = new HashSet<string>(catsSaved.Split('|'));
                for (int i = 0; i < CategoryCatalog.CeilingMep.Length; i++) _lbCats.SetItemChecked(i, set.Contains(CategoryCatalog.CeilingMep[i].Cat.ToString()));
            }
            LoadWorksets(new HashSet<string>(S("WsOffByModel", S("WsOff", "")).Split('|').Where(x => x.Length > 0)), !d.ContainsKey("WsOffByModel"));
            _cbSkipVert.Checked = S("SkipVert", "0") == "1";
            _nVertDeg.Enabled = _cbSkipVert.Checked;
            if (decimal.TryParse(S("VertDeg", ""), NumberStyles.Float, CultureInfo.InvariantCulture, out var vd))
                _nVertDeg.Value = Math.Max(_nVertDeg.Minimum, Math.Min(_nVertDeg.Maximum, vd));
            _cbVisible.Checked = S("VisibleOnly", "1") == "1";
            _tbMask.Text = S("Mask", _tbMask.Text);
            int bestText = _textTypes.Select((t, i) => (i, dd: Math.Abs(SystemLegendService.TextSizeMm(t) - 2.5))).OrderBy(x => x.dd).Select(x => x.i).DefaultIfEmpty(-1).First();
            int savedText = _textTypes.FindIndex(t => t.Name == S("Text", "\u0001"));
            if (_cmbText.Items.Count > 0) _cmbText.SelectedIndex = savedText >= 0 ? savedText : Math.Max(0, bestText);
            _cmbLabelMode.SelectedIndex = int.TryParse(S("LabelMode", "0"), out int lm) ? Math.Max(0, Math.Min(2, lm)) : 0;
            if (decimal.TryParse(S("Cluster", ""), NumberStyles.Float, CultureInfo.InvariantCulture, out var cm))
                _nCluster.Value = Math.Max(_nCluster.Minimum, Math.Min(_nCluster.Maximum, cm));
            if (decimal.TryParse(S("Dedupe", "5000"), NumberStyles.Float, CultureInfo.InvariantCulture, out var dd))
                _nDedupe.Value = Math.Max(_nDedupe.Minimum, Math.Min(_nDedupe.Maximum, dd));
            _cbSpread.Checked = S("Spread", "1") == "1";
            _cbLight.Checked = S("Light", "1") == "1";
            _cbHatchElements.Checked = S("HatchElements", "0") == "1";
            _cbPaint.Checked = S("Paint", "1") == "1";
            _cbPaintCeil.Checked = S("PaintCeil", "1") == "1";
            _cbDelete.Checked = S("Delete", "1") == "1";
            var cc = S("CeilColor", "150,150,150").Split(',');
            if (cc.Length == 3 && byte.TryParse(cc[0], out _cr) && byte.TryParse(cc[1], out _cg) && byte.TryParse(cc[2], out _cb)) PaintCeilButton();
            int pi = _patterns.FindIndex(p => !p.Solid && p.Name == S("CeilPattern", "\u0001"));
            if (pi < 0) pi = _patterns.FindIndex(p => !p.Solid && !p.Model);
            if (_cmbPattern.Items.Count > 0) _cmbPattern.SelectedIndex = Math.Max(0, pi);
            int.TryParse(S("HeightFrom", "0"), out int hf);
            _cmbHeightFrom.SelectedIndex = Math.Max(0, Math.Min(2, hf));
            var floorSources=_sources.Skip(1).ToList();
            int floorIndex=floorSources.FindIndex(s=>s.Key==S("FloorLink",CeilSourceSel?.Key??""));
            if(floorIndex<0&&CeilSourceSel!=null)floorIndex=floorSources.FindIndex(s=>s.Key==CeilSourceSel.Key);
            if(floorIndex<0)floorIndex=floorSources.FindIndex(s=>string.Equals(s.Group,"АР",StringComparison.OrdinalIgnoreCase));
            _cmbFloorLink.SelectedIndex=floorIndex;
            long.TryParse(S("FloorCategoryId","0"),NumberStyles.Integer,CultureInfo.InvariantCulture,out long floorCategory);
            LoadFloorCategories(floorCategory,S("FloorWs",""));
            _cbExcludeFloor.Checked=S("ExcludeFloor","0")=="1";
            _cbLabelArFloor.Checked=S("LabelArFloor","0")=="1";
            _cbNearestArFloor.Checked=S("NearestArFloor","0")=="1";
            _cbLabelCeilingGap.Checked=S("LabelCeilingGap","1")=="1";
            _cbLabelKrSlab.Checked=S("LabelKrSlab","0")=="1";
            _cmbRoomLink.SelectedIndex=_sources.Skip(1).ToList().FindIndex(s=>s.Key==S("RoomLink",CeilSourceSel?.Key??""));
            _roomNames.UnionWith(RoomNameGroups.Decode(S("RoomNames","")));
            _cbUseRooms.Checked=S("UseRooms","0")=="1";
            var krSources=_sources.Skip(1).ToList();
            int krIndex=krSources.FindIndex(s=>s.Key==S("KrLink",""));
            if(krIndex<0)krIndex=krSources.FindIndex(s=>string.Equals(s.Group,"КР",StringComparison.OrdinalIgnoreCase));
            _cmbKrLink.SelectedIndex=krIndex;
            long.TryParse(S("KrCategoryId","0"),NumberStyles.Integer,CultureInfo.InvariantCulture,out long krCategory);
            LoadKrCategories(krCategory,S("KrWorkset",""));
            UpdateRoomButton();UpdateScopeControls();
            (S("AreaMode", "0") == "1" ? _rbArea : _rbWholeView).Checked = true;
        }

        void SaveSettings(string catName)
        {
            try
            {
                
                string T(string x) => (x ?? "").Replace('\t', ' ').Replace('\r',' ').Replace('\n',' ');
                var o = Options;
                var sb = new StringBuilder();
                sb.AppendLine("CeilLink\t" + T(o.CeilingLink));
                sb.AppendLine("CeilCat\t" + T(catName));
                sb.AppendLine("CeilWs\t" + T(o.CeilingWorkset));
                sb.AppendLine("CeilLevels\t" + T(string.Join("|", o.CeilingLevels)));
                sb.AppendLine("Below\t" + (o.ShowBelow ? 1 : 0));
                sb.AppendLine("Above\t" + (o.ShowAbove ? 1 : 0));
                sb.AppendLine("Gap\t" + o.GapMm.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("Cats\t" + string.Join("|", o.Categories));
                sb.AppendLine("WsOffByModel\t" + T(string.Join("|", o.ExcludedWorksets)));
                sb.AppendLine("SkipVert\t" + (o.SkipVertical ? 1 : 0));
                sb.AppendLine("VertDeg\t" + o.VerticalDeg.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("VisibleOnly\t" + (o.VisibleOnly ? 1 : 0));
                sb.AppendLine("Mask\t" + T(o.LabelMask));
                sb.AppendLine("Text\t" + T(_textTypes[_cmbText.SelectedIndex].Name));
                sb.AppendLine("LabelMode\t" + o.LabelMode);
                sb.AppendLine("Cluster\t" + o.ClusterMm.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("Dedupe\t" + o.DedupeMm.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("Spread\t" + (o.SpreadLabels ? 1 : 0));
                sb.AppendLine("Light\t" + (o.LightGraphics ? 1 : 0));
                sb.AppendLine("HatchElements\t" + (o.HatchElements ? 1 : 0));
                sb.AppendLine("Paint\t" + (o.PaintElements ? 1 : 0));
                sb.AppendLine("PaintCeil\t" + (o.PaintCeiling ? 1 : 0));
                sb.AppendLine("Delete\t" + (o.DeleteOld ? 1 : 0));
                sb.AppendLine($"CeilColor\t{o.CeilR},{o.CeilG},{o.CeilB}");
                sb.AppendLine("CeilPattern\t" + T(o.CeilPattern));
                sb.AppendLine("HeightFrom\t" + o.HeightFrom);
                sb.AppendLine("LabelArFloor\t"+(o.LabelArFloorHeight?1:0));
                sb.AppendLine("NearestArFloor\t"+(o.UseNearestArFloor?1:0));
                sb.AppendLine("LabelCeilingGap\t"+(o.LabelCeilingGap?1:0));
                sb.AppendLine("LabelKrSlab\t"+(o.LabelKrSlabHeight?1:0));
                sb.AppendLine("FloorWs\t" + T(o.FloorWorkset));
                sb.AppendLine("FloorLink\t"+T(o.FloorLink));
                sb.AppendLine("FloorCategoryId\t"+o.FloorCategoryId.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("KrLink\t"+T(o.KrLink));
                sb.AppendLine("KrCategoryId\t"+o.KrCategoryId.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("KrWorkset\t"+T(o.KrWorkset));
                sb.AppendLine("ExcludeFloor\t"+(o.ExcludeFloorGeometry?1:0));
                sb.AppendLine("UseRooms\t"+(o.UseRoomFilter?1:0));
                sb.AppendLine("RoomLink\t"+T(o.RoomLink));
                sb.AppendLine("RoomNames\t"+RoomNameGroups.Encode(o.RoomNames));
                sb.AppendLine("AreaMode\t" + (o.AreaMode ? 1 : 0));
                var loadedKeys=new HashSet<string>(_sources.Select(s=>s.Key));
                foreach(var entry in savedSources)
                    if(!loadedKeys.Contains(entry.Key))sb.AppendLine(string.Join("\t",entry.Value));
                foreach (var s in _sources) sb.AppendLine($"Src\t{T(s.Key)}\t{(s.Use ? 1 : 0)}\t{T(s.Group)}\t{s.R}\t{s.G}\t{s.B}");
                if(!settingsLoaded)throw new IOException("Settings were not loaded safely.");
                LegacySettingsStore.Write(FilePath, sb.ToString(),ref settingsSnapshot,"CeilLink","CeilCat");
            }
            catch (Exception ex) { Warn("Не удалось сохранить настройки PBCord. "+ex.GetType().Name); }
        }

        // ============================================================ вспомогательное

        void Warn(string t) => WarnMessage(t);

        SettingsGroup Group(string text, int x, int y, int w, int h)
        {
            var g = new SettingsGroup { Text = text, Left = x, Top = y, Width = w, Height = h };
            Controls.Add(g);
            return g;
        }

        static void Lbl(SettingsNode p, string text, int x, int y, int w) =>
            p.Controls.Add(new SettingsLabel { Text = text, Left = x, Top = y, Width = w, AutoEllipsis = true });

        static ChoiceState Combo(SettingsNode p, int x, int y, int w)
        {
            var c = new ChoiceState();
            p.Controls.Add(new SettingsPanel { Left=x, Top=y, Width=w, Tag=c });
            return c;
        }
    }
    // Compatibility entry point; all state and domain operations live in the ViewModel.
    public sealed class AbCeilingForm : AbCeilingViewModel
    {
        public AbCeilingForm(DB.Document doc):base(doc){}
        public System.Windows.Forms.DialogResult ShowDialog(System.Windows.Forms.IWin32Window owner)
        {
            try { return FluentSettingsPresenter.Show(this,owner,DescribeDialog()); }
            finally { ClearMetadata(); }
        }
    }
}
