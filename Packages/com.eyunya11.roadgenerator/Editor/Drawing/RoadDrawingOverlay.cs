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

        private const string Help =
            "左クリック: 点を置く\n右クリック / Enter: 終わる\nEsc: やめる\nCtrl+Z: 1点戻す\n"
            + "Shift: 吸い付きを止める\nPageUp / PageDown: 高さ 1 m（Shiftで 5 m）";

        public bool visible => RoadDrawingTool.Active != null;

        public override VisualElement CreatePanelContent() =>
            CreatePanel(() => RoadDrawingTool.Active == null ? null : RoadDrawingTool.Active.Component);

        /// <param name="findComponent">今引いている道路網を返す。なければ null。</param>
        public static VisualElement CreatePanel(Func<RoadNetworkComponent> findComponent)
        {
            RoadDrawingSettings settings = RoadDrawingSettings.instance;
            var root = new VisualElement { style = { width = 260 } };

            // 同じ名前の種類があってもよいように、番号（Id）で選ぶ。
            var type = new PopupField<string>("種類")
            {
                formatListItemCallback = NameOf, formatSelectedValueCallback = NameOf,
            };
            var height = new DoubleField("地面からの高さ（m）") { isDelayed = true };
            var parallel = new Toggle("2本同時");
            var gap = new DoubleField("間隔（m、0で自動）") { isDelayed = true };
            var left = new Toggle("反対側に作る");
            Show();

            type.RegisterValueChangedCallback(change => Change(() => settings.TypeId = change.newValue));
            height.RegisterValueChangedCallback(change => Change(() => settings.HeightOffset = Clean(change.newValue)));
            parallel.RegisterValueChangedCallback(change => Change(() => settings.IsParallel = change.newValue));
            gap.RegisterValueChangedCallback(change => Change(() => settings.Gap = Math.Max(0, Clean(change.newValue))));
            left.RegisterValueChangedCallback(change => Change(() => settings.IsOnLeft = change.newValue));

            foreach (VisualElement field in new VisualElement[] { type, height, parallel, gap, left })
            {
                root.Add(field);
            }

            root.Add(new Label(Help) { style = { marginTop = 4, whiteSpace = WhiteSpace.Normal } });

            // 高さはキーでも、種類の一覧は設定画面でも変わる。
            root.schedule.Execute(Show).Every(RefreshInterval);
            return root;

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
