using System;
using System.Collections.Generic;
using System.Linq;
using RoadGenerator.Core;
using RoadGenerator.UnityRuntime;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace RoadGenerator.UnityEditorTools
{
    /// <summary>断面の図を見ながら、道路の種類を作る画面。直すと、引いてある道路も変わる。</summary>
    public sealed class RoadTypeWindow : EditorWindow
    {
        private const long RefreshInterval = 200;
        private const double LargestSize = 1;

        private static readonly RoadForm[] Forms = { RoadForm.Ground, RoadForm.Bridge, RoadForm.Tunnel };
        private static readonly RoadObjectKind[] Kinds = (RoadObjectKind[])Enum.GetValues(typeof(RoadObjectKind));

        // スクリプトを読み込み直しても、同じ種類を見せる。
        [SerializeField] private RoadNetworkComponent _component;
        [SerializeField] private string _typeId;
        [SerializeField] private int _form;
        [SerializeField] private int _band;

        private readonly List<RoadType> _types = new List<RoadType>();
        private string _shown;
        private Label _noNetwork;
        private VisualElement _editor;
        private ListView _list;
        private Button _copy;
        private Button _delete;
        private VisualElement _details;
        private Label _whyNot;
        private VisualElement _fields;
        private TextField _name;
        private PopupField<int> _speed;
        private ToggleButtonGroup _forms;
        private Toggle _hasOwn;
        private SectionDiagram _diagram;
        private Label _total;
        private VisualElement _sectionFields;
        private BandPanel _bandPanel;
        private DoubleField _kerbHeight;
        private DoubleField _kerbWidth;
        private DoubleField _sidewalkHeight;
        private ObjectPanel[] _objects;
        private Label _notes;

        /// <summary>種類を消してよいか尋ねる処理。テストで差し替える。</summary>
        public static Func<string, bool> Confirm { get; set; } =
            text => EditorUtility.DisplayDialog("道路の種類を消す", text, "消す", "やめる");

        private RoadType Type => _types.FirstOrDefault(type => type.Id == _typeId) ?? _types.FirstOrDefault();

        private RoadTypeAsset Asset => _component == null || _component.Types == null || Type == null
            ? null
            : _component.Types.Types.FirstOrDefault(asset => asset != null && ReferenceEquals(asset.Type, Type));

        private RoadForm Form => Forms[_form];

        /// <param name="component">null なら、選んでいるものか、シーンの最初の道路網。</param>
        /// <param name="typeId">初めに見せる種類。null なら、一覧の先頭。</param>
        public static RoadTypeWindow Open(RoadNetworkComponent component, string typeId)
        {
            var window = GetWindow<RoadTypeWindow>("道路の種類");
            window.minSize = new Vector2(620, 480);
            window._component = component;
            window._typeId = typeId;
            window.Refresh();
            return window;
        }

        /// <returns>範囲から外れていれば、近いほうの端。数字でなければ <paramref name="old"/>。</returns>
        internal static double Limit(double value, double smallest, double largest, double old) =>
            double.IsNaN(value) ? old : Math.Min(largest, Math.Max(smallest, value));

        internal static void SetShown(VisualElement element, bool isShown) =>
            element.style.display = isShown ? DisplayStyle.Flex : DisplayStyle.None;

        [MenuItem("Window/Road Generator/道路の種類")]
        private static void OpenFromMenu() => Open(null, null);

        private void OnEnable() => Undo.undoRedoPerformed += Refresh;

        private void OnDisable() => Undo.undoRedoPerformed -= Refresh;

        private void CreateGUI()
        {
            _noNetwork = new Label("シーンに道路網がありません。メニューの GameObject/Road Generator/道路網 で作ってください。")
            {
                name = "NoNetwork", style = { whiteSpace = WhiteSpace.Normal, marginTop = 8, marginLeft = 8 },
            };
            _editor = new VisualElement { name = "Editor", style = { flexGrow = 1 } };
            rootVisualElement.Add(_noNetwork);
            rootVisualElement.Add(_editor);
            var panes = new TwoPaneSplitView(0, 190, TwoPaneSplitViewOrientation.Horizontal);
            _editor.Add(panes);
            panes.Add(CreateList());
            panes.Add(CreateDetails());
            Refresh();

            // 設定画面やスクリプトから、種類の一覧や中身が変わることがある。
            rootVisualElement.schedule.Execute(Show).Every(RefreshInterval);
        }

        private VisualElement CreateList()
        {
            var pane = new VisualElement { style = { minWidth = 140 } };
            _list = new ListView(_types, 20, () => new Label { style = { paddingLeft = 6 } }, (item, index) =>
                ((Label)item).text = _types[index].Name + (CanEdit(_types[index]) ? "" : "（付属）"))
            {
                name = "Types", style = { flexGrow = 1 },
            };
            _list.selectionChanged += _ =>
            {
                if (_list.selectedIndex >= 0 && _list.selectedIndex < _types.Count)
                {
                    string id = _types[_list.selectedIndex].Id;
                    SelectLater(() => _typeId = id);
                }
            };
            _copy = new Button(Copy) { name = "Copy", text = "コピーして作る" };
            _delete = new Button(Delete) { name = "Delete", text = "種類を消す" };
            pane.Add(_list);
            pane.Add(_copy);
            pane.Add(_delete);
            return pane;
        }

        private VisualElement CreateDetails()
        {
            _details = new ScrollView
            {
                name = "Details", style = { flexGrow = 1, minWidth = 380, paddingLeft = 6, paddingRight = 6 },
            };
            _whyNot = new Label("付属の種類は直せません。「コピーして作る」で、自分の種類にしてから直してください。")
            {
                name = "WhyNot", style = { whiteSpace = WhiteSpace.Normal, marginTop = 4, marginBottom = 4 },
            };

            _fields = new VisualElement { name = "Fields" };
            _name = new TextField("名前") { name = "Name", isDelayed = true };
            _speed = new PopupField<int>(
                "設計速度", Enumerable.Range(0, 100).Where(DesignStandard.IsSupported).ToList(), 0,
                SpeedText, speed => DrawingText.InMenu(SpeedText(speed)))
            { name = "DesignSpeed" };
            _fields.Add(_name);
            _fields.Add(_speed);

            _forms = new ToggleButtonGroup { name = "Form", style = { marginTop = 6 } };
            foreach (string form in new[] { "地面", "高架", "トンネル" })
            {
                _forms.Add(new Button { text = form });
            }

            _hasOwn = new Toggle("専用の断面を使う") { name = "HasOwn" };
            _diagram = new SectionDiagram { name = "Diagram" };
            _total = new Label { name = "Total" };
            var scale = new Label("上は、上から見た道路。下は断面で、高さを強調しています。") { name = "Scale" };

            _sectionFields = new VisualElement { name = "Section" };
            _bandPanel = new BandPanel(ChangeBands) { name = "Band" };
            _kerbHeight = Size("KerbHeight", "縁石の高さ（m）", (section, value) =>
                section.KerbHeight = Limit(value, 0, LargestSize, section.KerbHeight));
            _kerbHeight.style.marginTop = 8;
            _kerbWidth = Size("KerbWidth", "縁石の幅（m）", (section, value) =>
                section.KerbWidth = Limit(value, 0, LargestSize, section.KerbWidth));
            _sidewalkHeight = Size("SidewalkHeight", "歩道の高さ（m）", (section, value) =>
                section.SidewalkHeight = Limit(value, 0, LargestSize, section.SidewalkHeight));
            var mirrors = new VisualElement { style = { flexDirection = FlexDirection.Row } };
            mirrors.Add(new Button(() => Mirror(true)) { name = "MirrorToRight", text = "左を右に写す" });
            mirrors.Add(new Button(() => Mirror(false)) { name = "MirrorToLeft", text = "右を左に写す" });
            foreach (VisualElement element in
                new[] { _bandPanel, _kerbHeight, _kerbWidth, _sidewalkHeight, mirrors })
            {
                _sectionFields.Add(element);
            }

            _objects = Kinds.Select(kind => new ObjectPanel(
                kind, (undoName, edit) => Change(undoName, type => edit(type.RowFor(kind))))).ToArray();
            _objects[0].style.marginTop = 8;
            _notes = new Label
            {
                name = "Notes", style = { whiteSpace = WhiteSpace.Normal, marginTop = 6, marginBottom = 6 },
            };

            // 付属の種類でも、高架やトンネルの断面を見たり、図で帯を選んだりはできる。
            var own = new VisualElement();
            own.Add(_hasOwn);
            foreach (VisualElement element in
                new[] { _whyNot, _fields, _forms, own, _diagram, scale, _total, _sectionFields }
                    .Concat(_objects).Append(_notes))
            {
                _details.Add(element);
            }

            _name.RegisterValueChangedCallback(input => Change("種類の名前を変える", type =>
            {
                type.Name = string.IsNullOrWhiteSpace(input.newValue) ? type.Name : input.newValue.Trim();
                return true;
            }));
            _speed.RegisterValueChangedCallback(input => Change("設計速度を変える", type =>
            {
                type.DesignSpeed = input.newValue;
                return true;
            }));
            _forms.RegisterValueChangedCallback(input =>
            {
                _form = Math.Max(0, Enumerable.Range(0, Forms.Length).ToList().FindIndex(i => input.newValue[i]));
                Refresh();
            });
            _hasOwn.RegisterValueChangedCallback(input => Change("専用の断面を使う", type =>
            {
                SetOwn(type, Form, input.newValue);
                return true;
            }));
            _diagram.BandClicked += band => SelectLater(() => _band = band);
            return _details;

            static string SpeedText(int speed) => $"{speed} km/h";

            DoubleField Size(string fieldName, string label, Action<RoadSection, double> set)
            {
                var field = new DoubleField(label) { name = fieldName, isDelayed = true };
                field.RegisterValueChangedCallback(input => ChangeSection(
                    label.Replace("（m）", "を変える"), section =>
                    {
                        set(section, input.newValue);
                        return true;
                    }));
                return field;
            }

            void Mirror(bool isLeftToRight) =>
                ChangeSection(isLeftToRight ? "左を右に写す" : "右を左に写す", section =>
                {
                    SectionEditing.Mirror(section, isLeftToRight);
                    return true;
                });
        }

        /// <summary>
        /// 選び直すのを、次の更新まで待つ。入力している途中の数字は、クリックで欄を離れたあとに届くので、
        /// すぐに選び直すと、新しく選んだほうに入ってしまう。
        /// </summary>
        private void SelectLater(Action select) => rootVisualElement.schedule.Execute(() =>
        {
            select();
            Refresh();
        });

        /// <summary>画面のすべてを読み直す。</summary>
        private void Refresh()
        {
            _shown = null;
            Show();
        }

        /// <summary>見せているものが変わっていれば、画面を読み直す。変わっていなければ、入力している途中の文字を残す。</summary>
        private void Show()
        {
            if (_editor == null)
            {
                return;
            }

            if (_component == null)
            {
                _component = FindNetwork();
            }

            _types.Clear();
            if (_component != null)
            {
                _types.AddRange(RoadDrawingSettings.TypesOf(_component));
            }

            RoadType type = Type;
            int bandCount = type?.SectionFor(Form).Bands.Count ?? 0;
            _band = Math.Min(Math.Max(0, _band), Math.Max(0, bandCount - 1));
            string look = string.Join("\n", _types.Select(item => $"{item.Id} {item.Name} {CanEdit(item)}")
                .Append($"{_component != null} {_component != null && _component.CanEdit} {_form} {_band}")
                .Append(type == null ? "" : JsonUtility.ToJson(type)));
            if (look == _shown)
            {
                return;
            }

            SetShown(_noNetwork, _component == null);
            SetShown(_editor, _component != null);
            _list.RefreshItems();
            _list.SetSelectionWithoutNotify(type == null ? Array.Empty<int>() : new[] { _types.IndexOf(type) });
            bool canEdit = type != null && CanEdit(type);
            _copy.SetEnabled(type != null && _component.CanEdit);
            _delete.SetEnabled(canEdit && _component.CanEdit);
            SetShown(_details, type != null);
            if (type != null)
            {
                ShowType(type, canEdit);
            }

            _shown = look;
        }

        private void ShowType(RoadType type, bool canEdit)
        {
            bool isGround = Form == RoadForm.Ground;
            bool hasOwn = (Form == RoadForm.Bridge && type.HasBridge) || (Form == RoadForm.Tunnel && type.HasTunnel);
            RoadSection section = type.SectionFor(Form);

            SetShown(_whyNot, !canEdit);
            _fields.SetEnabled(canEdit);
            _name.SetValueWithoutNotify(type.Name);
            _speed.SetValueWithoutNotify(type.DesignSpeed);
            _forms.SetValueWithoutNotify(ToggleButtonGroupState.CreateFromOptions(
                Forms.Select(form => form == Form).ToList()));
            SetShown(_hasOwn, !isGround);
            _hasOwn.SetEnabled(canEdit);
            _hasOwn.SetValueWithoutNotify(hasOwn);

            _diagram.Show(section, _band);
            _total.text = $"全幅 {section.Bands.Sum(band => band.Width):F2} m";
            _sectionFields.SetEnabled(canEdit && (isGround || hasOwn));
            _bandPanel.Show(section, _band);
            _kerbHeight.SetValueWithoutNotify(section.KerbHeight);
            _kerbWidth.SetValueWithoutNotify(section.KerbWidth);
            _sidewalkHeight.SetValueWithoutNotify(section.SidewalkHeight);
            for (int i = 0; i < Kinds.Length; i++)
            {
                // 断面とは別に、種類に1つずつ持つ。
                _objects[i].SetEnabled(canEdit);
                _objects[i].Show(type.RowFor(Kinds[i]));
            }

            _notes.text = type.IsValid
                ? string.Join("\n", RoadTypeChecker.Check(type, Form).Select(note => "目安: " + RoadTypeText.Note(note)))
                : "車線がないか、数字が正しくないため、この種類は使えません。ほかの種類をコピーして作ってください。";
        }

        private void Copy()
        {
            RoadTypeAsset copy = RoadTypeStore.Copy(_component, Type.Id);
            if (copy != null)
            {
                _typeId = copy.Type.Id;
                RoadDrawingSettings.instance.TypeId = _typeId;
            }

            RefreshAll();
        }

        private void Delete()
        {
            RoadType type = Type;
            string uses = $"開いているシーンでは、道路 {RoadTypeStore.CountUses(type.Id)}本が使っています"
                + "（閉じているシーンの道路は数えていません）。";
            if (Confirm(
                $"「{type.Name}」を消しますか。\n\n{uses}"
                + "使っている道路は、灰色の道路として残ります。\n\n"
                + "Ctrl+Zでは戻せません。アセットのファイルは、ごみ箱に入ります。"))
            {
                RoadTypeStore.Delete(_component, Asset);
                RefreshAll();
            }
        }

        private void Change(string undoName, Func<RoadType, bool> edit)
        {
            RoadTypeStore.Change(Asset, undoName, edit, _component);
            RefreshAll();
        }

        private void ChangeSection(string undoName, Func<RoadSection, bool> edit) =>
            Change(undoName, type => edit(type.SectionFor(Form)));

        private void ChangeBands(string undoName, Func<RoadSection, bool> edit, int selected)
        {
            _band = selected;
            ChangeSection(undoName, edit);
        }

        /// <summary>この画面と、引いている途中の仮の表示を、新しい種類で作り直す。</summary>
        private void RefreshAll()
        {
            Refresh();
            if (RoadDrawingTool.Active != null)
            {
                RoadDrawingTool.Active.Refresh();
            }
        }

        private bool CanEdit(RoadType type) => _component.Types != null && RoadTypeStore.CanEdit(
            _component.Types.Types.FirstOrDefault(asset => asset != null && ReferenceEquals(asset.Type, type)));

        /// <summary>高架かトンネルの、専用の断面を使うか決める。初めて使うときは、地面の断面から始める。</summary>
        private static void SetOwn(RoadType type, RoadForm form, bool hasOwn)
        {
            if (form == RoadForm.Bridge)
            {
                type.HasBridge = hasOwn;
                type.Bridge = type.Bridge.IsValid ? type.Bridge : type.Ground.Clone();
            }
            else if (form == RoadForm.Tunnel)
            {
                type.HasTunnel = hasOwn;
                type.Tunnel = type.Tunnel.IsValid ? type.Tunnel : type.Ground.Clone();
            }
        }

        private static RoadNetworkComponent FindNetwork()
        {
            GameObject selected = Selection.activeGameObject;
            RoadNetworkComponent found =
                selected == null ? null : selected.GetComponentInParent<RoadNetworkComponent>();
            return found != null ? found : FindFirstObjectByType<RoadNetworkComponent>();
        }
    }
}
