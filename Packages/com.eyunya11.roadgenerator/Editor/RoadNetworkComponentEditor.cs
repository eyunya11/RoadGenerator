using System.Linq;
using RoadGenerator.Core;
using RoadGenerator.UnityRuntime;
using UnityEditor;
using UnityEditor.EditorTools;
using UnityEditor.UIElements;
using UnityEngine.UIElements;

namespace RoadGenerator.UnityEditorTools
{
    /// <summary>道路網の設定画面（Inspector）。</summary>
    [CustomEditor(typeof(RoadNetworkComponent))]
    public sealed class RoadNetworkComponentEditor : Editor
    {
        private const long RefreshInterval = 500;

        /// <summary>画質をまとめて変える。Ctrl+Zで戻せる。</summary>
        public static void SetQuality(RoadNetworkComponent component, MeshQuality quality)
        {
            Undo.RecordObject(component, "画質を変える");
            component.Quality = quality;
            EditorUtility.SetDirty(component);
        }

        /// <summary>「止まれ」の標識の種類を変える。Ctrl+Zで戻せる。</summary>
        public static void SetStopSigns(RoadNetworkComponent component, StopSignStyle style)
        {
            Undo.RecordObject(component, "標識の種類を変える");
            component.StopSigns = style;
            EditorUtility.SetDirty(component);
            PrefabUtility.RecordPrefabInstancePropertyModifications(component);
        }

        /// <summary>信号の灯器の新旧を変える。Ctrl+Zで戻せる。</summary>
        public static void SetSignalAges(RoadNetworkComponent component, SignalAge ages)
        {
            Undo.RecordObject(component, "信号機の新旧を変える");
            component.SignalAges = ages;
            EditorUtility.SetDirty(component);
            PrefabUtility.RecordPrefabInstancePropertyModifications(component);
        }

        /// <summary>置く物のモデルの組が空なら、付属の組を入れる。Ctrl+Zで戻せる。</summary>
        public static void FillObjects(RoadNetworkComponent component)
        {
            Undo.RecordObject(component, "付属のモデルを入れる");
            RoadNetworkMenu.FillObjects(component);
            PrefabUtility.RecordPrefabInstancePropertyModifications(component);
        }

        /// <summary>前からあった重なりを、すべて交差点にする。Ctrl+Zで戻せる。</summary>
        public static void AddCrossings(RoadNetworkComponent component)
        {
            Undo.RecordObject(component, JunctionMenu.AddOverlaps);
            component.Edit(editor => editor.AddCrossings(component.Network.Roads.Select(road => road.Id).ToArray()));
            PrefabUtility.RecordPrefabInstancePropertyModifications(component);
        }

        /// <summary>道路を引く道具に切り替える。</summary>
        public static void StartDrawing(RoadNetworkComponent component)
        {
            if (Selection.activeGameObject == component.gameObject)
            {
                ToolManager.SetActiveTool<RoadDrawingTool>();
                return;
            }

            // 設定画面を固定していると、ほかのものを選んでいることがある。道具は、選んだあとでないと使えない。
            Selection.activeGameObject = component.gameObject;
            EditorApplication.delayCall += ToolManager.SetActiveTool<RoadDrawingTool>;
        }

        public override VisualElement CreateInspectorGUI()
        {
            var component = (RoadNetworkComponent)target;
            var root = new VisualElement();
            var count = new Label();
            var problems = new HelpBox("", HelpBoxMessageType.Warning);
            var draw = new Button(() => StartDrawing(component)) { text = "道路を引く" };
            root.Add(draw);
            root.Add(count);
            root.Add(problems);
            PopupField<StopSignStyle> signs = BandPanel.Choices<StopSignStyle>(
                "StopSigns", "「止まれ」の標識", EquipmentText.SignStyle);
            signs.AddToClassList(PopupField<StopSignStyle>.alignedFieldUssClassName);
            signs.RegisterValueChangedCallback(input => SetStopSigns(component, input.newValue));
            PopupField<SignalAge> ages = BandPanel.Choices<SignalAge>("SignalAges", "信号機の新旧", SignalText.Ages);
            ages.AddToClassList(PopupField<SignalAge>.alignedFieldUssClassName);
            ages.RegisterValueChangedCallback(input => SetSignalAges(component, input.newValue));
            var overlaps = new HelpBox("", HelpBoxMessageType.Info) { name = "Overlaps" };
            var addCrossings = new Button { text = "すべて交差点にする" };
            var noModels = new HelpBox(
                "「置く物のモデル」が空なので、街路樹、街灯、標識、信号が出ません。", HelpBoxMessageType.Warning) { name = "NoModels" };
            noModels.Add(new Button(() =>
            {
                FillObjects(component);
                Refresh();
            }) { text = "付属のモデルを入れる" });
            root.Add(noModels);
            addCrossings.clicked += () =>
            {
                AddCrossings(component);
                Refresh();
            };
            overlaps.Add(addCrossings);
            root.Add(overlaps);
            Refresh();
            root.schedule.Execute(Refresh).Every(RefreshInterval);

            AddField(root, "_types", "道路の種類");
            AddField(root, "_materials", "材質");
            AddField(root, "_objects", "置く物のモデル");
            root.Add(signs);
            root.Add(ages);
            AddField(root, "_hasColliders", "当たり判定");

            var quality = new Foldout { text = "画質" };
            var presets = new VisualElement { style = { flexDirection = FlexDirection.Row } };
            presets.Add(new Button(() => SetQuality(component, MeshQuality.Realistic)) { text = "リアル寄り" });
            presets.Add(new Button(() => SetQuality(component, MeshQuality.Simple)) { text = "低品質寄り" });
            quality.Add(presets);
            AddNumber(quality, "_quality.CurveError", "カーブのずれの上限（m）");
            AddField(quality, "_quality.Crown", "車道の中央を高くする");
            AddField(quality, "_quality.KerbShape", "縁石の段差");
            AddField(quality, "_quality.Lines", "線");
            AddField(quality, "_quality.DashedLines", "破線");
            AddField(quality, "_quality.RoadText", "「止まれ」の文字");
            AddField(quality, "_quality.Objects", "街路樹、街灯、標識、信号");
            AddNumber(quality, "_quality.ChunkLength", "区切る長さ（m、10以上）");
            root.Add(quality);
            return root;

            void Refresh()
            {
                if (component == null)
                {
                    return;
                }

                // Projectにあるプレハブそのものには、引く画面がない。
                draw.SetEnabled(component.CanEdit && !EditorUtility.IsPersistent(component));
                signs.SetValueWithoutNotify(component.StopSigns);
                ages.SetValueWithoutNotify(component.SignalAges);
                count.text = $"道路: {component.Network.Roads.Count} 本";
                noModels.style.display = component.CanEdit && RoadNetworkMenu.LacksObjects(component, component.Network)
                    ? DisplayStyle.Flex : DisplayStyle.None;
                int overlapCount = component.Index.Overlaps.Count;
                overlaps.text = $"交差点になっていない重なりが {overlapCount}か所あります";
                overlaps.style.display = overlapCount > 0 ? DisplayStyle.Flex : DisplayStyle.None;
                addCrossings.SetEnabled(component.CanEdit && !EditorUtility.IsPersistent(component));
                problems.text = string.Join("\n", component.Problems.Select(ProblemText.For));
                problems.style.display = component.Problems.Count > 0 ? DisplayStyle.Flex : DisplayStyle.None;
            }
        }

        // 打っている途中の数で作り直さないように、入力が終わってから反映する。
        private void AddNumber(VisualElement parent, string path, string label)
        {
            var field = new DoubleField(label) { isDelayed = true };
            field.AddToClassList(DoubleField.alignedFieldUssClassName);
            field.BindProperty(serializedObject.FindProperty(path));
            parent.Add(field);
        }

        private void AddField(VisualElement parent, string path, string label) =>
            parent.Add(new PropertyField(serializedObject.FindProperty(path), label));
    }
}
