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
    public class LowHeightViewModel : SettingsLayout
    {
        public bool UseAvf => false;
        public bool UseSurface => false;
        public bool UseProjection => false;
        class CatItem { public long Id; public string Name; public int Count; public override string ToString() => $"{Name}  ({Count})"; }

        readonly DB.Document _doc;
        readonly DialogModelMetadata _metadata = new DialogModelMetadata();
        readonly List<LhSource> _sources;          // [0] — основная модель
        readonly List<DB.TextNoteType> _textTypes;
        readonly List<HlPattern> _patterns;

        SettingsToggle _cbHatchElements;
        ChoiceState _cmbTarget, _cmbCat, _cmbMode, _cmbLevels, _cmbText, _cmbPattern, _cmbLabelMode;
        WFAS.UI.NumericSetting _nPrism;
        readonly CategorySelectionState _lbCats = new CategorySelectionState();
        readonly WFAS.UI.WorksetSelectionState _lbWs = new WFAS.UI.WorksetSelectionState();
        SettingsText _tbMask;
        SettingsButton _btnZoneColor;
        SettingsToggle _cbPaint, _cbDelete, _cbPaintZone, _cbSkipVert, _cbVisible;
        SettingsRadio _rbWholeView, _rbArea;
        WFAS.UI.NumericSetting _nCluster, _nVertDeg;
        ChoiceState _cmbTargetWs, _cmbTarget2, _cmbCat2, _cmbTargetWs2;
        SettingsToggle _cbTarget2, _cbLight, _cbZoneColors, _cbLightDepth, _cbSpread, _cbCombine, _cbDriveDepth;
        ChoiceState _cmbHeightFrom, _cmbFloorWs;
        WFAS.UI.NumericSetting _nDedupe;
        ChoiceState _cmbLightSet;
        SettingsButton _btnLevels;
        readonly HashSet<string> _levelSel = new HashSet<string>();
        byte _zr = 255, _zg = 0, _zb = 0;

        public LhOptions Options { get; private set; }
        public List<LhSource> Sources => _sources;
        public LhSource Target { get; private set; }
        public LhSource Target2 { get; private set; }
        public LhSource LevelsSource { get; private set; }

        public LowHeightViewModel(DB.Document doc)
        {
            _doc = doc;
            _textTypes = SystemLegendService.TextTypes(doc);
            _patterns = HighlightService.Patterns(doc);
            var ls = LinkSettings.Load();
            _sources = new List<LhSource>
            {
                new LhSource { Key = ModelSource.HostKey, Name = "Основная модель — " + doc.Title, IsHost = true, Doc = doc,
                               Group = ls.AutoGroup(doc.Title) == LinkSettings.NoGroup ? "" : ls.AutoGroup(doc.Title),
                               Transforms = new List<DB.Transform> { DB.Transform.Identity } }
            };
            foreach (var li in LinkService.ReadLinks(doc, ls).Where(l => l.Loaded))
            {
                var d = li.Instances.Select(i => i.GetLinkDocument()).FirstOrDefault(x => x != null);
                _sources.Add(new LhSource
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

        void BuildUi()
        {
            Text = "Проверка занижения высот ПЧ — " + VersionInfo.Full;







            // --- Зоны
            var g1 = Group("1. Зоны: с чем проверяем (например «Парковка» из АР и «Зоны светильников» из ЭОМ)", 8, 6, 984, 156);
            Lbl(g1, "Связь:", 10, 26, 60);
            _cmbTarget = Combo(g1, 72, 22, 380);
            foreach (var s in _sources.Skip(1)) _cmbTarget.Items.Add(s.Name);
            Lbl(g1, "Категория:", 466, 26, 76);
            _cmbCat = Combo(g1, 544, 22, 430);
            Lbl(g1, "Зона:", 10, 58, 60);
            _cmbMode = Combo(g1, 72, 54, 380);
            _cmbMode.Items.AddRange(new object[] { "по 3D-геометрии элементов (без объёма — призма)", "призма по габариту в плане" });
            Lbl(g1, "Высота призмы, мм:", 466, 58, 130);
            _nPrism = new WFAS.UI.NumericSetting { Minimum = 100, Maximum = 20000, Increment = 100, Value = 3000 };
            var _nPrismSlot = new SettingsPanel { Left=598, Top=54, Width=100, Tag=_nPrism };
            g1.Controls.Add(_nPrismSlot);
            Lbl(g1, "Рабочий набор:", 10, 90, 100);
            _cmbTargetWs = Combo(g1, 112, 86, 340);
            _cbPaintZone = new SettingsToggle { Text = "Закрашивать зону", Left = 466, Top = 88, Width = 160, Checked = true };
            g1.Controls.Add(_cbPaintZone);
            // область проверки — отдельная панель, чтобы переключатели не смешивались с другими
            var areaPanel = new SettingsPanel { Left = 632, Top = 84, Width = 344, Height = 28 };
            areaPanel.Controls.Add(new SettingsLabel { Text = "Область:", Left = 0, Top = 6, Width = 62 });
            _rbWholeView = new SettingsRadio { Text = "весь вид", Left = 64, Top = 3, Width = 90, Checked = true };
            _rbArea = new SettingsRadio { Text = "рамкой на плане", Left = 158, Top = 3, Width = 180 };
            areaPanel.Controls.AddRange(new SettingsNode[] { _rbWholeView, _rbArea });
            g1.Controls.Add(areaPanel);
            _rbArea.Hint = "После «Проверить» выделите прямоугольник на плане: проверяются зоны, задетые рамкой; " +
                                              "прежние метки удаляются только внутри рамки.";
            _cmbTarget.SelectedIndexChanged += (o, e) => LoadCategories();
            _cmbCat.SelectedIndexChanged += (o, e) => LoadTargetWorksets(null);

            _cbTarget2 = new SettingsToggle { Text = "Вторая связь зон:", Left = 10, Top = 124, Width = 150 };
            _cmbTarget2 = Combo(g1, 162, 120, 300);
            foreach (var s in _sources.Skip(1)) _cmbTarget2.Items.Add(s.Name);
            _cmbCat2 = Combo(g1, 468, 120, 266);
            _cmbTargetWs2 = Combo(g1, 740, 120, 234);
            g1.Controls.Add(_cbTarget2);




            _cbTarget2.CheckedChanged += (o, e) => UpdateTarget2();
            _cmbTarget2.SelectedIndexChanged += (o, e) => LoadCategories2(null);
            _cmbCat2.SelectedIndexChanged += (o, e) => LoadTargetWorksets2(null);

            // --- Источники
            var g2 = Group("2. Элементы: что проверяем (основная модель и связи) и их цвет", 8, 166, 640, 300);
            _cbVisible = new SettingsToggle
            {
                Text = "Только элементы, видимые на этом виде (фильтры, категории, скрытые элементы, режим связей)",
                Left = 10, Top = 264, Width = 620, Checked = true
            };
            g2.Controls.Add(_cbVisible);

            var g3 = Group("Категории элементов", 656, 166, 336, 300);

            foreach (var c in CategoryCatalog.Mep) _lbCats.Add(c.Name, c.Default);

            _cbSkipVert = new SettingsToggle { Text = "Без вертикальных: наклон более, °", Left = 10, Top = 262, Width = 240 };
            _nVertDeg = new WFAS.UI.NumericSetting { Minimum = 5, Maximum = 89, Value = 45 };
            var _nVertDegSlot = new SettingsPanel { Left=254, Top=260, Width=72, Tag=_nVertDeg };
            g3.Controls.AddRange(new SettingsNode[] { _cbSkipVert, _nVertDegSlot });
            _cbSkipVert.CheckedChanged += (o, e) => _nVertDeg.Enabled = _cbSkipVert.Checked;

            // --- Рабочие наборы
            var g4 = Group("3. Учитывать рабочие наборы проверяемых элементов", 8, 470, 480, 228);

            var all = new SettingsButton { Action = SettingsAction.SelectAllWorksets, Text = "Все", Left = 10, Top = 192, Width = 70, Height = 28 };
            var none = new SettingsButton { Action = SettingsAction.ClearWorksets, Text = "Снять", Left = 86, Top = 192, Width = 70, Height = 28 };
            var read = new SettingsButton { Action = SettingsAction.RefreshWorksets, Text = "Обновить список", Left = 330, Top = 192, Width = 140, Height = 28 };



            g4.Controls.AddRange(new SettingsNode[] { all, none, read });

            // --- Отображение
            var g5 = Group("4. Отображение на плане", 496, 470, 496, 228);
            Lbl(g5, "Отметка от уровней:", 10, 26, 130);
            _cmbLevels = Combo(g5, 142, 22, 230);
            _btnLevels = new SettingsButton { Action = SettingsAction.PickLevels, Left = 378, Top = 21, Width = 108, Height = 26, Text = "Уровни: все…" };

            g5.Controls.Add(_btnLevels);
            _cmbLevels.SelectedIndexChanged += (o, e) => { _levelSel.Clear(); UpdateLevelsButton(); };
            _cmbLevels.Items.Add("<основная модель>");
            foreach (var s in _sources.Skip(1)) _cmbLevels.Items.Add(s.Name);
            Lbl(g5, "Подпись:", 10, 58, 130);
            _tbMask = new SettingsText { Left = 142, Top = 54, Width = 180, Text = "{models} — {h} м" };
            g5.Controls.Add(new SettingsLabel { Left = 328, Top = 58, Width = 160, ForeColor = SystemColors.GrayText, Text = "{models} {h} {cat} {id}" });
            g5.Controls.Add(_tbMask);
            Lbl(g5, "Текст:", 10, 90, 130);
            _cmbText = Combo(g5, 142, 86, 344);
            foreach (var t in _textTypes) _cmbText.Items.Add($"{t.Name}  ({SystemLegendService.TextSizeMm(t):0.##} мм)");
            Lbl(g5, "Зона: цвет / штриховка:", 10, 122, 150);
            _btnZoneColor = new SettingsButton { Action = SettingsAction.PickColor, Left = 162, Top = 117, Width = 90, Height = 26 };

            _cmbPattern = Combo(g5, 258, 118, 228);
            foreach (var p in _patterns) _cmbPattern.Items.Add(p.ToString());
            _cbHatchElements = new SettingsToggle { Text = "Штриховка элементов (выбранный узор)", Left = 10, Top = 230, Width = 390, Height = 24 };
            g5.Controls.Add(_cbHatchElements);
            g5.Height = Math.Max(g5.Height, _cbHatchElements.Bottom + 10);
            Lbl(g5, "Подписи:", 10, 154, 130);
            _cmbLabelMode = Combo(g5, 142, 150, 196);
            g5.Controls.Add(new SettingsLabel { Left = 340, Top = 154, Width = 74, Text = "группа, мм:" });
            _nCluster = new WFAS.UI.NumericSetting { Minimum = 0, Maximum = 100000, Increment = 500, Value = 2000 };
            var _nClusterSlot = new SettingsPanel { Left=414, Top=150, Width=72, Tag=_nCluster };
            g5.Controls.Add(_nClusterSlot);
            _nCluster.Hint = "Участки элементов ближе этого расстояния подписываются вместе; 0 — одна группа подписей на всю зону.";
            _cmbLabelMode.Items.AddRange(new object[] { "общая на группу", "по разделам", "по элементам" });
            _cmbLabelMode.SelectedIndex = 0;
            _cbPaint = new SettingsToggle { Text = "Подкрашивать элементы цветами моделей", Left = 10, Top = 180, Width = 300, Height = 22, Checked = true };
            _cbDelete = new SettingsToggle { Text = "Удалить прежние метки", Left = 316, Top = 180, Width = 170, Height = 22, Checked = true };
            _cbLight = new SettingsToggle { Text = "Облегчённая графика для печати и DWG", Left = 10, Top = 202, Width = 300, Height = 22, Checked = true };
            g5.Controls.Add(_cbLight);
            _cbLight.Hint = "Упрощение контуров (0,5 мм на листе), отдельные редактируемые области, " +
                                               "невидимые контуры областей. Размер DWG и PDF зависит от геометрии.";
            g5.Controls.AddRange(new SettingsNode[] { _btnZoneColor, _cbPaint, _cbDelete });
            PaintZoneButton();

            // ---- 5. зоны светильников
            var g6 = Group("5. Зоны светильников, подписи и отметки", 8, 704, 984, 170);
            _cbZoneColors = new SettingsToggle { Text = "Разные цвета отметок: в зонах светильников — синий текст, в зонах проезда — красный", Left = 10, Top = 22, Width = 600, Height = 22 };
            g6.Controls.Add(new SettingsLabel { Text = "Зоны светильников — это:", Left = 620, Top = 25, Width = 160 });
            _cmbLightSet = Combo(g6, 782, 22, 192);
            _cmbLightSet.Items.AddRange(new object[] { "первая связь зон", "вторая связь зон" });
            _cmbLightSet.SelectedIndex = 1;
            _cbLightDepth = new SettingsToggle { Text = "Занимаемая высота зон светильников: к отметке дописывать, насколько элемент заходит в зону (от верха зоны до низа элемента)",
                                           Left = 10, Top = 50, Width = 964, Height = 22 };
            g6.Controls.Add(new SettingsLabel { Text = "Не повторять одинаковые подписи ближе, мм:", Left = 10, Top = 81, Width = 290 });
            _nDedupe = new WFAS.UI.NumericSetting { Minimum = 0, Maximum = 100000, Increment = 500, Value = 5000 };
            var _nDedupeSlot = new SettingsPanel { Left=302, Top=78, Width=90, Tag=_nDedupe };
            _cbSpread = new SettingsToggle { Text = "Раздвигать подписи, чтобы не накладывались друг на друга", Left = 420, Top = 79, Width = 554, Height = 22, Checked = true };
            _cbCombine = new SettingsToggle { Text = "Элемент в зоне проезда и в зоне светильников — одна марка (проезд) с глубиной в обеих зонах", Left = 10, Top = 108, Width = 640, Height = 22, Checked = true };
            _cbDriveDepth = new SettingsToggle { Text = "Глубина в зоне проезда — у всех марок проезда", Left = 660, Top = 108, Width = 314, Height = 22 };
            g6.Controls.Add(new SettingsLabel { Text = "Отметка элементов:", Left = 10, Top = 139, Width = 130 });
            _cmbHeightFrom = Combo(g6, 142, 136, 420);
            _cmbHeightFrom.Items.AddRange(new object[] { "от уровня", "от перекрытия АР под элементом (нет перекрытия — от уровня)", "только от перекрытия АР (нет перекрытия — «?»)" });
            _cmbHeightFrom.SelectedIndex = 0;
            g6.Controls.Add(new SettingsLabel { Text = "рабочий набор перекрытий:", Left = 572, Top = 139, Width = 170 });
            _cmbFloorWs = Combo(g6, 744, 136, 230); _cmbFloorWs.Editable=true; _cmbFloorWs.Text="2_Архитектуры";
            try
            {
                var wsNames = new SortedSet<string>(StringComparer.CurrentCultureIgnoreCase);
                foreach (DB.RevitLinkInstance li in new DB.FilteredElementCollector(_doc).OfClass(typeof(DB.RevitLinkInstance)))
                {
                    var ld = li.GetLinkDocument();
                    if (ld == null || !ld.IsWorkshared) continue;
                    foreach (var name in _metadata.WorksetNames(ld)) wsNames.Add(name);
                }
                foreach (var w in wsNames) _cmbFloorWs.Items.Add(w);
            }
            catch { }
            _cmbFloorWs.Enabled = false;
            _cmbHeightFrom.SelectedIndexChanged += (o, e) => _cmbFloorWs.Enabled = _cmbHeightFrom.SelectedIndex > 0;
            g6.Controls.AddRange(new SettingsNode[] { _cbZoneColors, _cbLightDepth, _nDedupeSlot, _cbSpread, _cbCombine, _cbDriveDepth });

            _cbCombine.Hint = "Например: «ВК — 2,350 м · в зоне проезда 150 мм · в зоне светильников 180 мм» (красным — марка зоны проезда). " +
                                                "В маске подписи можно поставить {dzp} и {dz} — числа встанут на эти места. Без галки — только марка зоны проезда.";
            _nDedupe.Hint = "Та же модель и та же отметка рядом — одна подпись. Один элемент в нескольких зонах подписывается один раз. 0 — не убирать повторы.";
            _cbLightDepth.Hint = "Например: «ВК — 2,350 м · в зоне светильников 180 мм». В маске подписи можно поставить {dz} — тогда число встанет на это место.";


            foreach (var s in _sources)
            {
                s.Use = true;
            }
        }


        void PaintZoneButton()
        {
            _btnZoneColor.BackColor = Color.FromArgb(_zr, _zg, _zb);
            _btnZoneColor.ForeColor = (_zr * 299 + _zg * 587 + _zb * 114) / 1000 > 140 ? Color.Black : Color.White;
            _btnZoneColor.Text = $"{_zr},{_zg},{_zb}";
        }

        LhSource TargetSource => _cmbTarget.SelectedIndex >= 0 ? _sources[_cmbTarget.SelectedIndex + 1] : null;

        void LoadCategories(string preferName = null)
        {
            _cmbCat.Items.Clear();
            var t = TargetSource;
            if (t?.Doc == null) return;
            List<CatItem> list;
            Interaction?.Busy(true);
            try { list=CategoriesOf(t.Doc); }
            finally { Interaction?.Busy(false); }
            foreach (var c in list) _cmbCat.Items.Add(c);
            long parking = (long)DB.BuiltInCategory.OST_Parking;
            int i = preferName != null ? list.FindIndex(c => c.Name == preferName) : -1;
            if (i < 0) i = list.FindIndex(c => c.Id == parking);
            if (list.Count > 0) _cmbCat.SelectedIndex = Math.Max(0, i);
            LoadTargetWorksets(null);
            LoadWorksets(null);
        }

        const string AllWs = "<все рабочие наборы>";

        LhSource TargetSource2 => _cmbTarget2.SelectedIndex >= 0 ? _sources[_cmbTarget2.SelectedIndex + 1] : null;

        void UpdateTarget2() => _cmbTarget2.Enabled = _cmbCat2.Enabled = _cmbTargetWs2.Enabled = _cbTarget2.Checked;

        /// <summary>Категории модели в связи с числом элементов.</summary>
        List<CatItem> CategoriesOf(DB.Document d) =>
            _metadata.Categories(d).Select(c=>new CatItem { Id=c.id, Name=c.name, Count=c.count }).ToList();

        void LoadCategories2(string preferName)
        {
            _cmbCat2.Items.Clear();
            List<CatItem> list;
            Interaction?.Busy(true);
            try{list=CategoriesOf(TargetSource2?.Doc);}finally{Interaction?.Busy(false);}
            foreach (var c in list) _cmbCat2.Items.Add(c);
            int i = preferName != null ? list.FindIndex(c => c.Name == preferName) : -1;
            if (i < 0) i = list.FindIndex(c => c.Name.IndexOf("светильник", StringComparison.CurrentCultureIgnoreCase) >= 0);
            if (i < 0) i = list.FindIndex(c => c.Id == (long)DB.BuiltInCategory.OST_LightingFixtures);
            if (list.Count > 0) _cmbCat2.SelectedIndex = Math.Max(0, i);
            LoadTargetWorksets2(null);
        }

        void LoadTargetWorksets2(string prefer)
        {
            string keep = prefer ?? (_cmbTargetWs2.SelectedItem as string);
            _cmbTargetWs2.Items.Clear();
            _cmbTargetWs2.Items.Add(AllWs);
            if (TargetSource2?.Doc != null && _cmbCat2.SelectedItem is CatItem cat)
                foreach (var (name, count) in _metadata.TargetWorksets(TargetSource2.Doc, cat.Id))
                    _cmbTargetWs2.Items.Add($"{name}  ({count})");
            int i = -1;
            if (!string.IsNullOrEmpty(keep))
                for (int k = 1; k < _cmbTargetWs2.Items.Count; k++)
                {
                    string it = (string)_cmbTargetWs2.Items[k];
                    if (it == keep || it.StartsWith(keep + "  (")) { i = k; break; }
                }
            _cmbTargetWs2.SelectedIndex = Math.Max(0, i);
        }

        static string WsName(ChoiceState c)
        {
            if (c.SelectedIndex <= 0) return "";
            string it = (string)c.SelectedItem;
            int p = it.LastIndexOf("  (", StringComparison.Ordinal);
            return p > 0 ? it.Substring(0, p) : it;
        }

        void LoadTargetWorksets(string prefer)
        {
            string keep = prefer ?? (_cmbTargetWs.SelectedItem as string);
            _cmbTargetWs.Items.Clear();
            _cmbTargetWs.Items.Add(AllWs);
            if (TargetSource?.Doc != null && _cmbCat.SelectedItem is CatItem cat)
                foreach (var (name, count) in _metadata.TargetWorksets(TargetSource.Doc, cat.Id))
                    _cmbTargetWs.Items.Add($"{name}  ({count})");
            int i = -1;
            if (!string.IsNullOrEmpty(keep))
                for (int k = 1; k < _cmbTargetWs.Items.Count; k++)
                {
                    string it = (string)_cmbTargetWs.Items[k];
                    if (it == keep || it.StartsWith(keep + "  (")) { i = k; break; }
                }
            _cmbTargetWs.SelectedIndex = Math.Max(0, i);
        }

        string TargetWsName()
        {
            if (_cmbTargetWs.SelectedIndex <= 0) return "";
            string it = (string)_cmbTargetWs.SelectedItem;
            int p = it.LastIndexOf("  (", StringComparison.Ordinal);
            return p > 0 ? it.Substring(0, p) : it;
        }

        DB.Document LevelsDoc => _cmbLevels.SelectedIndex > 0 ? _sources[_cmbLevels.SelectedIndex].Doc : _doc;

        void UpdateLevelsButton()
        {
            int n = _levelSel.Count;
            _btnLevels.Text = n == 0 ? "Уровни: все…" : $"Уровней: {n}…";
        }

        void PickLevels()
        {
            var levels = LowHeightService.LevelList(LevelsDoc);
            var picked=Interaction?.PickLevels("Уровни АР для отсчёта высоты","Высота считается от ближайшего отмеченного уровня ниже элемента. Ничего не отмечено — все уровни.",levels,_levelSel);
            if(picked==null)return;
            _levelSel.Clear();
            if(picked.Count!=levels.Count) _levelSel.UnionWith(picked);
            UpdateLevelsButton();
        }

        void LoadWorksets(HashSet<string> excluded, bool legacy=false)
        {
            _lbWs.Load(_sources.Select(s => (s.Key, s.Name, (IEnumerable<string>)_metadata.WorksetNames(s.Doc))), excluded, legacy);
        }

        internal void RecordMetadata(WFAS.Diagnostics.RunDiagnostics diagnostics)=>_metadata.Record(diagnostics);
        internal void ClearMetadata()=>_metadata.Clear();

        internal SettingsDialogDefinition DescribeDialog()
        {
            return new SettingsDialogDefinition("Проверка занижения высот ПЧ","Зоны проверки • модели • оформление результатов",new[] {new[] {0},new[] {1,2,3},new[] {4,5}},TryAccept,
                button=>{
                    if(button.Action==SettingsAction.PickColor)
                    {
                        var chosen=Interaction?.PickColor(Color.FromArgb(_zr,_zg,_zb));
                        if(chosen.HasValue){_zr=chosen.Value.R;_zg=chosen.Value.G;_zb=chosen.Value.B;PaintZoneButton();}
                    }
                    else if(button.Action==SettingsAction.PickLevels) PickLevels();
                    else if(button.Action==SettingsAction.SelectAllWorksets) _lbWs.SetAll(true);
                    else if(button.Action==SettingsAction.ClearWorksets) _lbWs.SetAll(false);
                    else if(button.Action==SettingsAction.RefreshWorksets) { _metadata.Clear(); LoadWorksets(null); }
                },
                _sources.Select(source=>new WFAS.UI.FluentModelRow{Name=source.Name,GetUse=()=>source.Use,SetUse=v=>source.Use=v,GetGroup=()=>source.Group,SetGroup=v=>source.Group=v,GetColor=()=>Color.FromArgb(source.R,source.G,source.B),SetColor=v=>{source.R=v.R;source.G=v.G;source.B=v.B;}}),1,_lbWs,3,_lbCats,2,"low_height.ini",new[]{"Target","Category"});
        }

        bool TryAccept()
        {
            if (TargetSource == null || !(_cmbCat.SelectedItem is CatItem cat)) { Warn("Выберите связь и категорию зон."); return false; }
            CatItem cat2 = null;
            if (_cbTarget2.Checked && (TargetSource2 == null || (cat2 = _cmbCat2.SelectedItem as CatItem) == null))
            { Warn("Выберите вторую связь и категорию зон (или снимите галку «Вторая связь зон»)."); return false; }
            foreach(var s in _sources)s.Group=(s.Group??"").Trim();
            if (!_sources.Any(s => s.Use)) { Warn("Отметьте модели с проверяемыми элементами."); return false; }
            var cats = CategoryCatalog.Mep.Where((c, i) => _lbCats.GetItemChecked(i)).Select(c => c.Cat).ToList();
            if (cats.Count == 0) { Warn("Отметьте категории элементов."); return false; }
            if (_cmbText.SelectedIndex < 0) { Warn("Выберите тип текста для подписей."); return false; }

            Target = TargetSource;
            Target2 = _cbTarget2.Checked ? TargetSource2 : null;
            LevelsSource = _cmbLevels.SelectedIndex > 0 ? _sources[_cmbLevels.SelectedIndex] : null;
            Options = new LhOptions
            {
                TargetLink = Target.Key, TargetCategoryId = cat.Id, PrismMode = _cmbMode.SelectedIndex == 1,
                PrismHeightMm = (double)_nPrism.Value, Categories = cats,
                ExcludedWorksets = _lbWs.Excluded(),
                LevelsLink = LevelsSource?.Key ?? "", LabelMask = _tbMask.Text.Trim(),
                TextTypeId = _textTypes[_cmbText.SelectedIndex].Id,
                ZoneR = _zr, ZoneG = _zg, ZoneB = _zb,
                ZonePattern = _cmbPattern.SelectedIndex >= 0 && !_patterns[_cmbPattern.SelectedIndex].Solid ? _patterns[_cmbPattern.SelectedIndex].Name : "",
                PaintElements = _cbPaint.Checked, DeleteOld = _cbDelete.Checked,
                PaintZone = _cbPaintZone.Checked, TargetWorkset = TargetWsName(),
                LabelMode = Math.Max(0, _cmbLabelMode.SelectedIndex),
                ClusterMm = (double)_nCluster.Value,
                SkipVertical = _cbSkipVert.Checked, VerticalDeg = (double)_nVertDeg.Value,
                VisibleOnly = _cbVisible.Checked,
                LightGraphics = _cbLight.Checked, HatchElements = _cbHatchElements.Checked,
                ZoneColors = _cbZoneColors.Checked, LightDepth = _cbLightDepth.Checked, LightSet = Math.Max(0, _cmbLightSet.SelectedIndex),
                DedupeMm = (double)_nDedupe.Value, SpreadLabels = _cbSpread.Checked,
                CombineZones = _cbCombine.Checked, DriveDepth = _cbDriveDepth.Checked,
                HeightFrom = Math.Max(0, _cmbHeightFrom.SelectedIndex), FloorWorkset = _cmbFloorWs.Text.Trim(),
                AreaMode = _rbArea.Checked,
                LevelNames = new HashSet<string>(_levelSel),
                UseTarget2 = _cbTarget2.Checked, TargetLink2 = TargetSource2?.Key ?? "",
                TargetCategoryId2 = cat2?.Id ?? 0, TargetWorkset2 = WsName(_cmbTargetWs2)
            };
            SaveSettings(cat.Name);
            return true;
        }

        // ------------------------------------------------------------ настройки

        string settingsSnapshot;
        bool settingsLoaded;
        static string FilePath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "PBCord", "low_height.ini");

        readonly Dictionary<string,string[]> savedSources=new Dictionary<string,string[]>();
        void LoadSettings()
        {
            var d = new Dictionary<string, string>();
            var src = savedSources;
            try
            {
                foreach (var line in LegacySettingsStore.Read(FilePath,out settingsSnapshot,"Target","Category"))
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
            // зоны: сохранённая связь или первая связь ЭОМ
            int ti = _sources.Skip(1).ToList().FindIndex(s => s.Key == S("Target", ""));
            if (ti < 0) ti = _sources.Skip(1).ToList().FindIndex(s => s.Group == "ЭОМ");
            if (_cmbTarget.Items.Count > 0) { _cmbTarget.SelectedIndex = Math.Max(0, ti); LoadCategories(S("Category", null)); }
            _cmbMode.SelectedIndex = S("Prism", "0") == "1" ? 1 : 0;
            if (decimal.TryParse(S("PrismH", ""), NumberStyles.Float, CultureInfo.InvariantCulture, out var ph)) _nPrism.Value = Math.Max(_nPrism.Minimum, Math.Min(_nPrism.Maximum, ph));
            var catsSaved = S("Cats", null);
            if (catsSaved != null)
            {
                var set = new HashSet<string>(catsSaved.Split('|'));
                for (int i = 0; i < CategoryCatalog.Mep.Length; i++) _lbCats.SetItemChecked(i, set.Contains(CategoryCatalog.Mep[i].Cat.ToString()));
            }
            LoadWorksets(new HashSet<string>(S("WsOffByModel", S("WsOff", "")).Split('|').Where(x => x.Length > 0)), !d.ContainsKey("WsOffByModel"));
            int li = _sources.ToList().FindIndex(s => !s.IsHost && s.Key == S("Levels", "\u0001"));
            if (li < 0) li = _sources.ToList().FindIndex(s => !s.IsHost && s.Group == "АР");
            _cmbLevels.SelectedIndex = Math.Max(0, li);
            _levelSel.Clear();
            foreach (var n in S("LevelNames", "").Split('|').Where(x => x.Length > 0)) _levelSel.Add(n);
            UpdateLevelsButton();
            _cbPaintZone.Checked = S("PaintZone", "1") == "1";
            _cmbLabelMode.SelectedIndex = int.TryParse(S("LabelMode", "0"), out int lm) ? Math.Max(0, Math.Min(2, lm)) : 0;
            if (decimal.TryParse(S("Cluster", ""), NumberStyles.Float, CultureInfo.InvariantCulture, out var cm)) _nCluster.Value = Math.Max(_nCluster.Minimum, Math.Min(_nCluster.Maximum, cm));
            _cbSkipVert.Checked = S("SkipVert", "0") == "1";
            _cbVisible.Checked = S("VisibleOnly", "1") == "1";
            _cbLight.Checked = S("Light", "1") == "1";
            _cbHatchElements.Checked = S("HatchElements", "0") == "1";
            _cbZoneColors.Checked = S("ZoneColors", "0") == "1";
            _cbLightDepth.Checked = S("LightDepth", "0") == "1";
            _cmbLightSet.SelectedIndex = S("LightSet", "1") == "0" ? 0 : 1;
            if (decimal.TryParse(S("Dedupe", "5000"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var dedupe))
                _nDedupe.Value = Math.Max(_nDedupe.Minimum, Math.Min(_nDedupe.Maximum, dedupe));
            _cbSpread.Checked = S("Spread", "1") == "1";
            _cbCombine.Checked = S("Combine", "1") == "1";
            _cbDriveDepth.Checked = S("DriveDepth", "0") == "1";
            int.TryParse(S("HeightFrom", "0"), out int hf);
            _cmbHeightFrom.SelectedIndex = Math.Max(0, Math.Min(2, hf));
            _cmbFloorWs.Text = S("FloorWs", "2_Архитектуры");
            (S("AreaMode", "0") == "1" ? _rbArea : _rbWholeView).Checked = true;
            if (decimal.TryParse(S("VertDeg", ""), NumberStyles.Float, CultureInfo.InvariantCulture, out var vd)) _nVertDeg.Value = Math.Max(_nVertDeg.Minimum, Math.Min(_nVertDeg.Maximum, vd));
            _nVertDeg.Enabled = _cbSkipVert.Checked;
            LoadTargetWorksets(S("TargetWs", ""));
            // вторая связь зон: сохранённая или первая связь АР
            int t2 = _sources.Skip(1).ToList().FindIndex(x => x.Key == S("Target2", "\u0001"));
            if (t2 < 0) t2 = _sources.Skip(1).ToList().FindIndex(x => x.Group == "АР");
            if (_cmbTarget2.Items.Count > 0)
            {
                _cmbTarget2.SelectedIndex = Math.Max(0, t2);
                LoadCategories2(S("Category2", null));
                LoadTargetWorksets2(S("TargetWs2", ""));
            }
            _cbTarget2.Checked = S("UseTarget2", "0") == "1";
            UpdateTarget2();
            _tbMask.Text = S("Mask", _tbMask.Text);
            int bestText = _textTypes.Select((t, i) => (i, dd: Math.Abs(SystemLegendService.TextSizeMm(t) - 2.5))).OrderBy(x => x.dd).Select(x => x.i).DefaultIfEmpty(-1).First();
            int savedText = _textTypes.FindIndex(t => t.Name == S("Text", "\u0001"));
            if (_cmbText.Items.Count > 0) _cmbText.SelectedIndex = savedText >= 0 ? savedText : Math.Max(0, bestText);
            var zc = S("Zone", "255,0,0").Split(',');
            if (zc.Length == 3 && byte.TryParse(zc[0], out _zr) && byte.TryParse(zc[1], out _zg) && byte.TryParse(zc[2], out _zb)) PaintZoneButton();
            int pi = _patterns.FindIndex(p => !p.Solid && p.Name == S("Pattern", "\u0001"));
            if (pi < 0) pi = _patterns.FindIndex(p => !p.Solid && !p.Model);
            if (_cmbPattern.Items.Count > 0) _cmbPattern.SelectedIndex = Math.Max(0, pi);
            _cbPaint.Checked = S("Paint", "1") == "1";
            _cbDelete.Checked = S("Delete", "1") == "1";
        }

        void SaveSettings(string catName)
        {
            try
            {
                
                string T(string x) => (x ?? "").Replace('\t', ' ').Replace('\r',' ').Replace('\n',' ');
                var o = Options;
                var sb = new StringBuilder();
                sb.AppendLine("Target\t" + T(o.TargetLink)); sb.AppendLine("Category\t" + T(catName));
                sb.AppendLine("Prism\t" + (o.PrismMode ? 1 : 0)); sb.AppendLine("PrismH\t" + o.PrismHeightMm.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("Cats\t" + string.Join("|", o.Categories));
                sb.AppendLine("WsOffByModel\t" + T(string.Join("|", o.ExcludedWorksets)));
                sb.AppendLine("Levels\t" + T(o.LevelsLink)); sb.AppendLine("Mask\t" + T(o.LabelMask));
                sb.AppendLine("Text\t" + T(_textTypes[_cmbText.SelectedIndex].Name));
                sb.AppendLine($"Zone\t{o.ZoneR},{o.ZoneG},{o.ZoneB}"); sb.AppendLine("Pattern\t" + T(o.ZonePattern));
                sb.AppendLine("Paint\t" + (o.PaintElements ? 1 : 0)); sb.AppendLine("Delete\t" + (o.DeleteOld ? 1 : 0));
                sb.AppendLine("LabelMode\t" + o.LabelMode);
                sb.AppendLine("UseTarget2\t" + (o.UseTarget2 ? 1 : 0));
                sb.AppendLine("Target2\t" + T(o.TargetLink2));
                sb.AppendLine("Category2\t" + T((_cmbCat2.SelectedItem as CatItem)?.Name ?? ""));
                sb.AppendLine("TargetWs2\t" + T(o.TargetWorkset2));
                sb.AppendLine("Cluster\t" + o.ClusterMm.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("SkipVert\t" + (o.SkipVertical ? 1 : 0));
                sb.AppendLine("VisibleOnly\t" + (o.VisibleOnly ? 1 : 0));
                sb.AppendLine("Light\t" + (o.LightGraphics ? 1 : 0));
                sb.AppendLine("HatchElements\t" + (o.HatchElements ? 1 : 0));
                sb.AppendLine("ZoneColors\t" + (o.ZoneColors ? 1 : 0));
                sb.AppendLine("LightDepth\t" + (o.LightDepth ? 1 : 0));
                sb.AppendLine("LightSet\t" + o.LightSet);
                sb.AppendLine("Dedupe\t" + o.DedupeMm.ToString(System.Globalization.CultureInfo.InvariantCulture));
                sb.AppendLine("Spread\t" + (o.SpreadLabels ? 1 : 0));
                sb.AppendLine("Combine\t" + (o.CombineZones ? 1 : 0));
                sb.AppendLine("DriveDepth\t" + (o.DriveDepth ? 1 : 0));
                sb.AppendLine("HeightFrom\t" + o.HeightFrom);
                sb.AppendLine("FloorWs\t" + (o.FloorWorkset ?? "").Replace('\t', ' '));
                sb.AppendLine("AreaMode\t" + (o.AreaMode ? 1 : 0));
                sb.AppendLine("VertDeg\t" + o.VerticalDeg.ToString(CultureInfo.InvariantCulture));
                sb.AppendLine("PaintZone\t" + (o.PaintZone ? 1 : 0)); sb.AppendLine("TargetWs\t" + T(o.TargetWorkset));
                sb.AppendLine("LevelNames\t" + T(string.Join("|", o.LevelNames)));
                var loadedKeys=new HashSet<string>(_sources.Select(s=>s.Key));
                foreach(var entry in savedSources)
                    if(!loadedKeys.Contains(entry.Key))sb.AppendLine(string.Join("\t",entry.Value));
                foreach (var s in _sources) sb.AppendLine($"Src\t{T(s.Key)}\t{(s.Use ? 1 : 0)}\t{T(s.Group)}\t{s.R}\t{s.G}\t{s.B}");
                if(!settingsLoaded)throw new IOException("Settings were not loaded safely.");
                LegacySettingsStore.Write(FilePath, sb.ToString(),ref settingsSnapshot,"Target","Category");
            }
            catch (Exception ex) { Warn("Не удалось сохранить настройки PBCord. "+ex.GetType().Name); }
        }

        // ------------------------------------------------------------ helpers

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
    public sealed class LowHeightForm : LowHeightViewModel
    {
        public LowHeightForm(DB.Document doc):base(doc){}
        public System.Windows.Forms.DialogResult ShowDialog(System.Windows.Forms.IWin32Window owner)
        {
            try { return FluentSettingsPresenter.Show(this,owner,DescribeDialog()); }
            finally { ClearMetadata(); }
        }
    }
}
