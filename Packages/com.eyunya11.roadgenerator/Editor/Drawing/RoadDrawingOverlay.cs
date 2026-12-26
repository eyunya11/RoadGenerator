using System;
using System.Collections.Generic;
using System.Linq;
using RoadGenerator.Core;
using RoadGenerator.UnityRuntime;
using UnityEditor;
using UnityEditor.Overlays;
using UnityEngine.UIElements;

namespace RoadGenerator.UnityEditorTools
{
    /// <summary>道路を引く道具を使っている間だけ、Sceneの画面に出る欄。</summary>
    [Overlay(typeof(SceneView), "RoadGenerator.Drawing", "道路を引く", true)]
    public sealed class RoadDrawingOverlay : Overlay, ITransientOverlay
    {
        private const long RefreshInterval = 200;

        /// <summary>Sceneを描き、キーを受け取る部品の名前。Unityが付けている。</summary>
        private const string SceneName = "unity-scene-view-camera-rect";

        private const string Help =
            "左クリック: 点を置く\n右クリック / Enter: 終わる\nEsc: やめる\nCtrl+Z: 1点戻す\n"
            + "Shift: 吸い付きを止める\nPageUp / PageDown: 高さ 1 m（Shiftで 5 m）";

        private const string EditingHelp =
            "ドラッグ: 角、端、カーブ、まっすぐな所、範囲の両端、横断歩道を動かす（Ctrlでゆっくり）\n角をクリック: 選ぶ\n"
            + "Shift + クリック / ドラッグ: 選ぶ、囲んで選ぶ\n右クリック: 種類、半径、横断歩道、交差点の設備などのメニュー\n"
            + "Delete: 選んだものを消す\nPageUp / PageDown: 選んだものの高さ 0.1 m（Shiftで 1 m、Ctrlで 1 cm）";

        // 使う人から見て、1つの機能に見えるものをまとめる。
        private static readonly (string Name, SnapKind[] Kinds)[] SnapGroups =
        {
            ("道路の端", new[] { SnapKind.RoadEnd }),
            ("道路の途中", new[] { SnapKind.RoadMiddle, SnapKind.RoadSquare }),
            ("まっすぐ", new[] { SnapKind.Straight }),
            ("直角", new[] { SnapKind.Square }),
            ("45度", new[] { SnapKind.Diagonal }),
            ("近くの道路と平行・直角", new[] { SnapKind.Parallel, SnapKind.ParallelSquare }),
            ("延長線", new[] { SnapKind.Extension }),
            ("前と同じ長さ", new[] { SnapKind.SameLength }),
            ("X方向・Z方向", new[] { SnapKind.AxisX, SnapKind.AxisZ }),
            ("元の向き（動かすとき）", new[] { SnapKind.Original }),
        };

        public bool visible => RoadDrawingTool.Active != null;

        public override VisualElement CreatePanelContent()
        {
            var root = new VisualElement();
            root.Add(JunctionPanel.Create(() => RoadDrawingTool.Active));
            root.Add(SelectionPanel.Create(() => RoadDrawingTool.Active));
            root.Add(RangePanel.Create(() => RoadDrawingTool.Active));
            root.Add(TidyPanel.Create(() => RoadDrawingTool.Active));
            VisualElement drawing = CreatePanel(
                () => RoadDrawingTool.Active == null ? null : RoadDrawingTool.Active.Component);
            drawing.name = "Drawing";
            root.Add(drawing);
            ShowDrawing();
            root.schedule.Execute(ShowDrawing).Every(RefreshInterval);
            root.RegisterCallback<ClickEvent>(_ => ReturnKeys());
            return root;

            // 欄を押すと焦点がSceneから外れ、Escなどのキーが道具に届かなくなる。
            // 文字や数字を打つ欄だけは、続けて打てるように残す。
            void ReturnKeys()
            {
                if (!TakesText(root.focusController?.focusedElement))
                {
                    containerWindow?.rootVisualElement.Q<IMGUIContainer>(SceneName)?.Focus();
                }
            }

            // 欄が縦に長いと、その下の道路が見えない。見本を見ている間に使うのは、端をつなぐときの「種類」だけ。
            void ShowDrawing()
            {
                TidyKind? kind = RoadDrawingTool.Active == null ? null : RoadDrawingTool.Active.Tidier?.Kind;
                drawing.style.display = kind == null || kind == TidyKind.Connect
                    ? DisplayStyle.Flex : DisplayStyle.None;
            }
        }

        /// <summary>キーで文字や数字を打つ欄か。</summary>
        public static bool TakesText(Focusable focused) => focused is TextField || focused is DoubleField;

        /// <param name="findComponent">今引いている道路網を返す。なければ null。</param>
        public static VisualElement CreatePanel(Func<RoadNetworkComponent> findComponent)
        {
            RoadDrawingSettings settings = RoadDrawingSettings.instance;
            var root = new VisualElement { style = { width = 260 } };

            // 同じ名前の種類があってもよいように、番号（Id）で選ぶ。
            var type = new PopupField<string>("種類")
            {
                formatListItemCallback = id => DrawingText.InMenu(NameOf(id)), formatSelectedValueCallback = NameOf,
            };
            var editTypes = new Button(() =>
            {
                RoadNetworkComponent component = findComponent();
                if (component != null)
                {
                    RoadTypeWindow.Open(component, settings.TypeFor(component)?.Id);
                }
            }) { name = "EditTypes", text = "種類を作る・直す" };
            var height = new DoubleField("地面からの高さ（m）") { isDelayed = true };
            var parallel = new Toggle("2本同時");
            var gap = new DoubleField("間隔（m、0で自動）") { isDelayed = true };
            var left = new Toggle("反対側に作る");

            var toggles = new List<Toggle>();
            var snaps = new Foldout { text = "吸い付き", value = false, viewDataKey = "RoadGenerator.Snaps" };
            var all = new VisualElement { style = { flexDirection = FlexDirection.Row } };
            all.Add(new Button(() => ChangeAllSnaps(true)) { text = "すべてオン" });
            all.Add(new Button(() => ChangeAllSnaps(false)) { text = "すべてオフ" });
            snaps.Add(all);
            foreach ((string name, SnapKind[] kinds) in SnapGroups)
            {
                var toggle = new Toggle(name);
                toggle.RegisterValueChangedCallback(change => Change(() => settings.SetSnaps(kinds, change.newValue)));
                toggles.Add(toggle);
                snaps.Add(toggle);
            }

            Show();

            type.RegisterValueChangedCallback(change => Change(() => settings.TypeId = change.newValue));
            height.RegisterValueChangedCallback(change => Change(() => settings.HeightOffset = Clean(change.newValue)));
            parallel.RegisterValueChangedCallback(change => Change(() => settings.IsParallel = change.newValue));
            gap.RegisterValueChangedCallback(change => Change(() => settings.Gap = Math.Max(0, Clean(change.newValue))));
            left.RegisterValueChangedCallback(change => Change(() => settings.IsOnLeft = change.newValue));

            foreach (VisualElement field in new VisualElement[] { type, editTypes, height, parallel, gap, left, snaps })
            {
                root.Add(field);
            }

            root.Add(new Label(Help) { style = { marginTop = 4, whiteSpace = WhiteSpace.Normal } });

            // 開いたままだと欄が縦に長くなり、その下の道路を指せない。
            var editing = new Foldout
            {
                text = "引いた道路を直す操作", value = false, viewDataKey = "RoadGenerator.EditingHelp",
            };
            editing.Add(new Label(EditingHelp) { style = { whiteSpace = WhiteSpace.Normal } });
            root.Add(editing);

            // 高さはキーでも、種類の一覧は設定画面でも変わる。
            root.schedule.Execute(Show).Every(RefreshInterval);
            return root;

            void ChangeAllSnaps(bool isOn) =>
                Change(() => settings.SetSnaps(SnapGroups.SelectMany(group => group.Kinds).ToArray(), isOn));

            void Change(Action change)
            {
                change();
                Show();
                if (RoadDrawingTool.Active != null)
                {
                    RoadDrawingTool.Active.Refresh();
                }
            }

            void Show()
            {
                RoadNetworkComponent component = findComponent();
                if (component == null)
                {
                    return;
                }

                RoadType selected = settings.TypeFor(component);
                type.choices = RoadDrawingSettings.TypesOf(component).Select(item => item.Id).ToList();
                type.SetValueWithoutNotify(selected?.Id);
                ShowNumber(height, settings.HeightOffset);
                parallel.SetValueWithoutNotify(settings.IsParallel);
                ShowNumber(gap, settings.GapFor(selected));
                left.SetValueWithoutNotify(settings.IsOnLeft);
                for (int i = 0; i < toggles.Count; i++)
                {
                    toggles[i].SetValueWithoutNotify(!SnapGroups[i].Kinds.Any(settings.SnapsOff.Contains));
                }

                gap.style.display = left.style.display =
                    settings.IsParallel ? DisplayStyle.Flex : DisplayStyle.None;
            }

            string NameOf(string id)
            {
                RoadNetworkComponent component = findComponent();
                IEnumerable<RoadType> types =
                    component == null ? Array.Empty<RoadType>() : RoadDrawingSettings.TypesOf(component);
                return types.FirstOrDefault(item => item.Id == id)?.Name ?? "";
            }
        }

        /// <summary>入力している途中の文字は、書き直さずに残す。</summary>
        private static void ShowNumber(DoubleField field, double value)
        {
            if (!(field.focusController?.focusedElement is VisualElement focused) || !field.Contains(focused))
            {
                field.SetValueWithoutNotify(value);
            }
        }

        private static double Clean(double value) => double.IsNaN(value) || double.IsInfinity(value) ? 0 : value;
    }
}
