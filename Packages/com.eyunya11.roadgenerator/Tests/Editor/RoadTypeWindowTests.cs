using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using RoadGenerator.Core;
using RoadGenerator.UnityRuntime;
using UnityEditor;
using UnityEditor.EditorTools;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace RoadGenerator.UnityEditorTools.Tests
{
    public class RoadTypeWindowTests : RoadEditingFixture
    {
        private const string Folder = "Assets/RoadTypeWindowTests";
        private const string Avenue = "city-avenue";

        private RoadTypeWindow _window;
        private string _oldFolder;
        private Func<string, bool> _confirm;

        [SetUp]
        public void OpenTheWindow()
        {
            _oldFolder = RoadTypeStore.Folder;
            _confirm = RoadTypeWindow.Confirm;
            RoadTypeStore.Folder = Folder;
            _window = RoadTypeWindow.Open(Component, RoadTestScene.City);
        }

        [TearDown]
        public void CloseTheWindow()
        {
            _window.Close();
            RoadTypeStore.Folder = _oldFolder;
            RoadTypeWindow.Confirm = _confirm;
            Use(Bent());
            AssetDatabase.DeleteAsset(Folder);
        }

        private RoadType Type => Component.Types.Find(RoadDrawingSettings.instance.TypeId);

        private RoadSection Section => Type.Ground;

        [Test]
        public void StandardTypes_AreOnlyShown()
        {
            Assert.That(ListedTypes().Select(type => type.Id), Is.EqualTo(StandardRoadTypes.All.Select(type => type.Id)));
            Assert.That(Names(), Has.All.EndsWith("（付属）"));
            Assert.That(Get<TextField>("Name").value, Is.EqualTo("街の2車線"));
            Assert.That(Get<VisualElement>("Fields").enabledSelf, Is.False);
            Assert.That(Get<Label>("WhyNot").style.display.value, Is.EqualTo(DisplayStyle.Flex));
            Assert.That(Get<Button>("Delete").enabledSelf, Is.False);
            Assert.That(Get<Label>("Total").text, Is.EqualTo("全幅 11.00 m"));
            Assert.That(Get<Label>("Scale").text, Does.Contain("強調"));
        }

        [Test]
        public void Copy_IsSelectedAndDrawnNext()
        {
            Click("Copy");

            Assert.That(ListedTypes(), Has.Length.EqualTo(6));
            Assert.That(Get<TextField>("Name").value, Is.EqualTo("街の2車線 のコピー"));
            Assert.That(Names().Last(), Is.EqualTo("街の2車線 のコピー"));
            Assert.That(Get<ListView>("Types").selectedIndex, Is.EqualTo(5));
            Assert.That(Get<VisualElement>("Fields").enabledSelf);
            Assert.That(Get<Label>("WhyNot").style.display.value, Is.EqualTo(DisplayStyle.None));
            Assert.That(Type.Name, Is.EqualTo("街の2車線 のコピー"));
        }

        [UnityTest]
        public IEnumerator BandWidth_ChangesTheRoads()
        {
            yield return CopyForTheRoad();
            float size = RoadTestScene.Size(Component, 0).x;
            yield return ClickBand(5);

            Assert.That(Width.value, Is.EqualTo(2));
            Width.value = 4;
            Assert.That(Section.Bands[5].Width, Is.EqualTo(4));
            Assert.That(RoadTestScene.Size(Component, 0).x, Is.Not.EqualTo(size));
            Assert.That(Get<Label>("Total").text, Is.EqualTo("全幅 13.00 m"));

            foreach ((double value, double expected) in new (double, double)[]
                { (1000, 30), (-5, 0.1), (3, 3), (double.NaN, 3), (double.PositiveInfinity, 30) })
            {
                Width.value = value;
                Assert.That(Section.Bands[5].Width, Is.EqualTo(expected), $"{value}");
                Assert.That(Width.value, Is.EqualTo(expected), $"{value}");
            }
        }

        [UnityTest]
        public IEnumerator Bands_AreAddedMovedAndRemoved()
        {
            yield return CopyForTheRoad();
            yield return ClickBand(1);
            AssertBands("歩道 路肩 車線 車線 路肩 歩道", 1);

            Click("AddRight");
            AssertBands("歩道 路肩 路肩 車線 車線 路肩 歩道", 2);
            Kind.value = BandKind.Median;
            AssertBands("歩道 路肩 中央分離帯 車線 車線 路肩 歩道", 2);
            Click("MoveRight");
            AssertBands("歩道 路肩 車線 中央分離帯 車線 路肩 歩道", 3);
            Click("AddLeft");
            AssertBands("歩道 路肩 車線 中央分離帯 中央分離帯 車線 路肩 歩道", 3);
            Click("RemoveBand");
            Click("MoveLeft");
            AssertBands("歩道 路肩 中央分離帯 車線 車線 路肩 歩道", 2);
            Click("RemoveBand");
            AssertBands("歩道 路肩 車線 車線 路肩 歩道", 2);

            yield return ClickBand(5);
            Assert.That(Get<Button>("MoveRight").enabledSelf, Is.False);
            Assert.That(Get<Button>("MoveLeft").enabledSelf);
            Click("RemoveBand");
            AssertBands("歩道 路肩 車線 車線 路肩", 4);
        }

        [UnityTest]
        public IEnumerator LastLane_CannotBeRemoved()
        {
            yield return CopyForTheRoad();
            yield return ClickBand(2);
            Assert.That(Kind.enabledSelf);
            Click("RemoveBand");
            Assert.That(Section.Bands[2].Kind, Is.EqualTo(BandKind.Lane));
            Assert.That(Kind.enabledSelf, Is.False);
            Assert.That(Get<Button>("RemoveBand").enabledSelf, Is.False);
        }

        [UnityTest]
        public IEnumerator Lines_AreChosenWhereTheyCanBeDrawn()
        {
            yield return CopyForTheRoad();
            yield return ClickBand(0);
            Assert.That(IsShown("Direction"), Is.False);
            Assert.That(IsShown("Line"), Is.False);

            yield return ClickBand(2);
            Assert.That(IsShown("Direction"));
            Assert.That(IsShown("Line"));
            Get<PopupField<LineStyle>>("Line").value = LineStyle.Solid;
            Get<PopupField<LineColor>>("LineColor").value = LineColor.Orange;
            Assert.That(Section.Bands[2].RightLine, Is.EqualTo(LineStyle.Solid));
            Assert.That(Section.Bands[2].RightLineColor, Is.EqualTo(LineColor.Orange));
            Get<PopupField<LineStyle>>("Line").value = LineStyle.None;
            Assert.That(IsShown("LineColor"), Is.False);

            LaneDirection old = Section.Bands[2].Direction;
            Get<PopupField<LaneDirection>>("Direction").value = LaneDirection.Both;
            Assert.That(old, Is.Not.EqualTo(LaneDirection.Both));
            Assert.That(Section.Bands[2].Direction, Is.EqualTo(LaneDirection.Both));
        }

        [UnityTest]
        public IEnumerator Mirror_CopiesOneSide()
        {
            yield return CopyForTheRoad();
            yield return ClickBand(0);
            Width.value = 3.5;
            Click("MirrorToRight");
            Assert.That(Section.Bands.Last().Width, Is.EqualTo(3.5));

            yield return ClickBand(5);
            Width.value = 2.5;
            Click("MirrorToLeft");
            Assert.That(Section.Bands[0].Width, Is.EqualTo(2.5));
        }

        [UnityTest]
        public IEnumerator SectionNumbers_AreKeptInRange()
        {
            yield return CopyForTheRoad();
            Get<DoubleField>("KerbHeight").value = 0.1;
            Assert.That(Section.KerbHeight, Is.EqualTo(0.1));
            Assert.That(Get<Label>("Notes").text, Does.Contain("縁石の高さ"));
            Get<DoubleField>("KerbHeight").value = 0.25;
            Assert.That(Get<Label>("Notes").text, Is.Empty);
            Get<DoubleField>("KerbWidth").value = 9;
            Assert.That(Section.KerbWidth, Is.EqualTo(1));
            Get<DoubleField>("SidewalkHeight").value = -1;
            Assert.That(Section.SidewalkHeight, Is.Zero);
            Get<PopupField<int>>("DesignSpeed").value = 60;
            Assert.That(Type.DesignSpeed, Is.EqualTo(60));
        }

        [UnityTest]
        public IEnumerator Bridge_HasItsOwnSection()
        {
            yield return CopyForTheRoad();
            yield return ClickBand(0);
            Assert.That(IsShown("HasOwn"), Is.False);
            Choose(RoadForm.Bridge);
            var own = Get<Toggle>("HasOwn");
            Assert.That(IsShown("HasOwn"));
            Assert.That(own.value, Is.False);
            Assert.That(Get<VisualElement>("Section").enabledSelf, Is.False);

            own.value = true;
            Assert.That(Type.HasBridge);
            Assert.That(JsonUtility.ToJson(Type.Bridge), Is.EqualTo(JsonUtility.ToJson(Type.Ground)));
            Width.value = 1;
            Assert.That(Type.Bridge.Bands[0].Width, Is.EqualTo(1));
            Assert.That(Type.Ground.Bands[0].Width, Is.EqualTo(2));

            own.value = false;
            Assert.That(Width.value, Is.EqualTo(2));
            own.value = true;
            Assert.That(Width.value, Is.EqualTo(1));

            Choose(RoadForm.Tunnel);
            Assert.That(own.value, Is.False);
            Choose(RoadForm.Ground);
            Assert.That(Width.value, Is.EqualTo(2));
        }

        [UnityTest]
        public IEnumerator Name_IsShownInTheDrawingPanel()
        {
            yield return CopyForTheRoad();
            Get<TextField>("Name").value = " 商店街 ";
            Assert.That(Type.Name, Is.EqualTo("商店街"));
            Assert.That(Names().Last(), Is.EqualTo("商店街"));
            var types = RoadDrawingOverlay.CreatePanel(() => Component).Q<PopupField<string>>();
            Assert.That(types.formatListItemCallback(types.value), Is.EqualTo("商店街"));

            Get<TextField>("Name").value = "  ";
            Assert.That(Type.Name, Is.EqualTo("商店街"));
            Assert.That(Get<TextField>("Name").value, Is.EqualTo("商店街"));
        }

        /// <summary>一覧では、文字の「/」が階層の区切りになり、「40 km/h」が「40 km」の中の「h」に分かれてしまう。</summary>
        [UnityTest]
        public IEnumerator Lists_DoNotSplitTheNames()
        {
            yield return CopyForTheRoad();
            Get<TextField>("Name").value = "A/B";
            var speed = Get<PopupField<int>>("DesignSpeed");
            Assert.That(speed.formatListItemCallback(40), Is.EqualTo("40 km／h"));
            Assert.That(speed.formatSelectedValueCallback(40), Is.EqualTo("40 km/h"));

            string id = Type.Id;
            foreach (VisualElement panel in new[]
            {
                RoadDrawingOverlay.CreatePanel(() => Component),
                SelectionPanel.Create(() => RoadDrawingTool.Active),
                TidyPanel.Create(() => RoadDrawingTool.Active),
            })
            {
                var types = panel.Q<PopupField<string>>();
                Assert.That(types.formatListItemCallback(id), Is.EqualTo("A／B"));
                Assert.That(types.formatSelectedValueCallback(id), Is.EqualTo("A/B"));
            }
        }

        /// <summary>続けて押すときに、別の欄を押してしまわないようにする。</summary>
        [UnityTest]
        public IEnumerator Buttons_StayInPlace()
        {
            yield return CopyForTheRoad();
            yield return ClickBand(0);
            yield return Wait();
            float place = Get<Button>("AddRight").worldBound.y;
            Assert.That(place, Is.GreaterThan(0));
            yield return ClickBand(2);
            yield return Wait();
            Assert.That(IsShown("Direction"));
            Assert.That(Get<Button>("AddRight").worldBound.y, Is.EqualTo(place));
        }

        [UnityTest]
        public IEnumerator Undo_IsShown()
        {
            yield return CopyForTheRoad();
            yield return ClickBand(0);
            Width.value = 5;
            Click("AddRight");
            Undo.PerformUndo();
            AssertBands("歩道 路肩 車線 車線 路肩 歩道", 1);
            Undo.PerformUndo();
            yield return ClickBand(0);
            Assert.That(Width.value, Is.EqualTo(2));
            Undo.PerformRedo();
            Assert.That(Width.value, Is.EqualTo(5));
        }

        [UnityTest]
        public IEnumerator SelectingAnotherType_ShowsIt()
        {
            yield return CopyForTheRoad();
            Get<ListView>("Types").SetSelection(Index(Avenue));
            yield return WaitFor(() => Get<TextField>("Name").value == "都会の大通り");
            Assert.That(Get<TextField>("Name").value, Is.EqualTo("都会の大通り"));
            Assert.That(Get<VisualElement>("Fields").enabledSelf, Is.False);
            Assert.That(Type.Name, Is.EqualTo("街の2車線 のコピー"), "次に引く種類は変えない");
        }

        [UnityTest]
        public IEnumerator Delete_AsksFirst()
        {
            RoadTestScene.Add(Component.Network, RoadTestScene.City, new Vec3(0, 0, 80), new Vec3(60, 0, 80));
            RoadTestScene.Add(Component.Network, RoadTestScene.City, new Vec3(0, 0, 120), new Vec3(60, 0, 120));
            yield return CopyForTheRoad();
            string asked = "";
            RoadTypeWindow.Confirm = text =>
            {
                asked = text;
                return false;
            };
            Click("Delete");
            Assert.That(asked, Does.Contain("3本").And.Contain("街の2車線 のコピー").And.Contain("閉じているシーン"));
            Assert.That(ListedTypes(), Has.Length.EqualTo(6));

            RoadTypeWindow.Confirm = _ => true;
            Click("Delete");
            Assert.That(ListedTypes(), Has.Length.EqualTo(5));
            Assert.That(Component.Network.Roads, Has.Count.EqualTo(3));
            Assert.That(Component.Problems, Is.Not.Empty);
            Assert.That(Get<TextField>("Name").value, Is.Not.Empty);
        }

        [UnityTest]
        public IEnumerator Drawing_GoesOnWithTheNewShape()
        {
            yield return CopyForTheRoad();
            Input.Click(new Vector3(0, 0, 60));
            Input.Move(new Vector3(40, 0, 60));
            float width = PreviewWidth();
            yield return ClickBand(0);
            Width.value = 5;
            Assert.That(RoadDrawingTool.Active.Points, Has.Count.EqualTo(1));
            Assert.That(PreviewWidth(), Is.EqualTo(width + 3).Within(1e-3));
            yield return Wait();
            Assert.That(PreviewCount(), Is.EqualTo(1));

            float PreviewWidth() => RoadTestScene.Roads(Component)
                .Single(road => road.name.StartsWith("仮の道路"))
                .GetComponentInChildren<MeshFilter>(true).sharedMesh.bounds.size.z;
        }

        [UnityTest]
        public IEnumerator Tidying_GoesOnAndCanBeDecided()
        {
            yield return CopyForTheRoad();
            RoadDrawingTool tool = RoadDrawingTool.Active;
            Input.Click(new Vector3(20, 0, 0), EventModifiers.Shift);
            tool.Tidier.Begin(TidyKind.Slope);
            Assert.That(tool.Tidier.Kind, Is.EqualTo(TidyKind.Slope));
            yield return ClickBand(0);
            Width.value = 5;
            Assert.That(tool.Tidier.Kind, Is.EqualTo(TidyKind.Slope));
            Assert.That(PreviewCount(), Is.EqualTo(1));
            tool.Tidier.Decide();
            Assert.That(tool.Tidier.Kind, Is.Null);
        }

        [UnityTest]
        public IEnumerator MissingNetwork_IsReplaced()
        {
            Object.DestroyImmediate(Component.gameObject);
            yield return WaitForTheTimer();
            Assert.That(Get<Label>("NoNetwork").style.display.value, Is.EqualTo(DisplayStyle.Flex));
            Assert.That(Get<VisualElement>("Editor").style.display.value, Is.EqualTo(DisplayStyle.None));

            RoadTestScene.Show(RoadTestScene.TwoRoads());
            yield return WaitForTheTimer();
            Assert.That(Get<Label>("NoNetwork").style.display.value, Is.EqualTo(DisplayStyle.None));
            Assert.That(ListedTypes(), Has.Length.EqualTo(5));
        }

        [Test]
        public void ListWithoutTypes_IsShown()
        {
            Component.Types = ScriptableObject.CreateInstance<RoadTypeCatalog>();
            _window = RoadTypeWindow.Open(Component, null);
            Assert.That(ListedTypes(), Is.Empty);
            Assert.That(Get<VisualElement>("Details").style.display.value, Is.EqualTo(DisplayStyle.None));
            Assert.That(Get<Button>("Copy").enabledSelf, Is.False);
        }

        [UnityTest]
        public IEnumerator BrokenType_IsShown()
        {
            yield return CopyForTheRoad();
            RoadTypeAsset asset = Component.Types.Types.Last();
            asset.Type.Ground.Bands.Clear();
            yield return WaitForTheTimer();
            Assert.That(Get<Label>("Notes").text, Does.Contain("使えません"));
            Assert.That(IsShown("Band"), Is.False);
        }

        [Test]
        public void DrawingPanel_OpensTheWindow()
        {
            _window.Close();
            RoadDrawingSettings.instance.TypeId = Avenue;
            VisualElement panel = RoadDrawingOverlay.CreatePanel(() => Component);
            Input.View.rootVisualElement.Add(panel);
            Click(panel.Q<Button>("EditTypes"));
            panel.RemoveFromHierarchy();

            _window = EditorWindow.GetWindow<RoadTypeWindow>();
            Assert.That(Get<TextField>("Name").value, Is.EqualTo("都会の大通り"));
            Assert.That(ToolManager.activeToolType, Is.EqualTo(typeof(RoadDrawingTool)));
        }

        [UnityTest]
        public IEnumerator Trees_AppearAlongTheRoads()
        {
            Assert.That(Row(RoadObjectKind.StreetTree).enabledSelf, Is.False, "付属の種類は直せない");
            yield return CopyForTheRoad();
            Assert.That(Component.Objects, Is.Null);
            Assert.That(Trees(), Is.Zero);

            Row(RoadObjectKind.StreetTree).Q<Toggle>("IsOn").value = true;
            Component.RebuildAll();
            Assert.That(Component.Objects, Is.Not.Null, "モデルの組が空なら、付属の組を入れる");
            int trees = Trees();
            Assert.That(trees, Is.GreaterThan(4));

            Undo.PerformUndo();
            Component.RebuildAll();
            Assert.That(Component.Objects, Is.Null);
            Assert.That(Type.StreetTree.IsOn, Is.False);
            Assert.That(Trees(), Is.Zero);
        }

        [UnityTest]
        public IEnumerator ObjectNumbers_AreKeptInRange()
        {
            yield return CopyForTheRoad();
            VisualElement row = Row(RoadObjectKind.StreetTree);
            row.Q<Toggle>("IsOn").value = true;
            Component.RebuildAll();
            int trees = Trees();
            var spacing = row.Q<DoubleField>("Spacing");
            spacing.value = 10;
            Component.RebuildAll();
            Assert.That(Trees(), Is.EqualTo(trees * 2).Within(2));

            foreach ((double typed, double used) in new[] { (0.0, 1.0), (1000.0, 200.0), (double.NaN, 200.0), (30.0, 30.0) })
            {
                spacing.value = typed;
                Assert.That(Type.StreetTree.Spacing, Is.EqualTo(used), $"{typed}");
                Assert.That(spacing.value, Is.EqualTo(used), $"{typed}");
            }

            var edge = row.Q<DoubleField>("EdgeDistance");
            edge.value = -1;
            Assert.That(Type.StreetTree.EdgeDistance, Is.Zero);
            edge.value = 11;
            Assert.That(Type.StreetTree.EdgeDistance, Is.EqualTo(10));
        }

        [UnityTest]
        public IEnumerator ObjectSide_MakesTheTypeUneven()
        {
            yield return CopyForTheRoad();
            VisualElement row = Row(RoadObjectKind.StreetLight);
            row.Q<Toggle>("IsOn").value = true;
            Assert.That(CanSwap(), Is.False);
            row.Q<PopupField<RoadSide>>("Side").value = RoadSide.Left;
            Assert.That(CanSwap());

            Road road = Road;
            Assert.That(
                RoadObjectPlacer.Place(
                    Component.Index.Shape(road.Id), Type, road.Ranges, Component.Quality).Select(item => item.Side),
                Is.Not.Empty.And.All.EqualTo(RoadSide.Left));

            bool CanSwap()
            {
                Action<IReadOnlyList<RoadMenuItem>> present = RoadMenu.Present;
                bool canSwap = false;
                RoadMenu.Present = items => canSwap = items.Single(item => item.Path == "左右を入れ替える").IsEnabled;
                Input.RightClick(new Vector3(6, 0, 0));
                RoadMenu.Present = present;
                return canSwap;
            }
        }

        [UnityTest]
        public IEnumerator Spacing_AlsoChangesTheRanges()
        {
            yield return CopyForTheRoad();
            RoadNetworkMenu.FillObjects(Component);
            Component.Edit(editor => editor.AddRange(
                RoadId, new RoadRange { Start = 0, End = 60, Kind = RangeKind.Objects, IsOn = true }));
            Component.RebuildAll();
            int trees = Trees();
            Assert.That(trees, Is.GreaterThan(2));

            Row(RoadObjectKind.StreetTree).Q<DoubleField>("Spacing").value = 10;
            Component.RebuildAll();
            Assert.That(Trees(), Is.EqualTo(trees * 2).Within(1));
        }

        [UnityTest]
        public IEnumerator NarrowSidewalk_IsNotedForTrees()
        {
            yield return CopyForTheRoad();
            Assert.That(Get<Label>("Notes").text, Does.Not.Contain("街路樹"));
            Row(RoadObjectKind.StreetTree).Q<Toggle>("IsOn").value = true;
            Assert.That(Get<Label>("Notes").text, Does.Contain("街路樹を置く歩道").And.Contain("3.50 m"));
            Choose(RoadForm.Bridge);
            yield return Wait();
            Assert.That(Get<Label>("Notes").text, Does.Not.Contain("街路樹"), "高架には植えない");
            Assert.That(Row(RoadObjectKind.StreetTree).enabledSelf, "断面に関係なく直せる");
        }

        [UnityTest]
        public IEnumerator Copy_KeepsTheObjects()
        {
            yield return CopyForTheRoad();
            Row(RoadObjectKind.StreetLight).Q<Toggle>("IsOn").value = true;
            Row(RoadObjectKind.StreetLight).Q<DoubleField>("Spacing").value = 25;
            Click("Copy");
            Assert.That((Type.StreetLight.IsOn, Type.StreetLight.Spacing), Is.EqualTo((true, 25.0)));
            Assert.That(Component.Types.Types, Has.Count.EqualTo(7));
        }

        [UnityTest]
        public IEnumerator OlderTypeFile_GetsTheFirstValues()
        {
            yield return CopyForTheRoad();
            string path = AssetDatabase.GetAssetPath(Component.Types.Types.Last());
            string[] lines = File.ReadAllLines(path);
            int first = Array.FindIndex(lines, line => line.TrimStart().StartsWith("StreetTree:"));
            Assert.That(first, Is.GreaterThan(0));
            string older = $"{Folder}/Older.asset";
            File.WriteAllLines(older, lines.Take(first));
            AssetDatabase.ImportAsset(older);

            RoadType type = AssetDatabase.LoadAssetAtPath<RoadTypeAsset>(older).Type;
            Assert.That(type.Ground.Bands, Is.Not.Empty);
            Assert.That((type.StreetTree.IsOn, type.StreetTree.Spacing), Is.EqualTo((false, 20.0)));
            Assert.That((type.StreetLight.IsOn, type.StreetLight.Spacing), Is.EqualTo((false, 40.0)));
        }

        private int Trees() => Component.GetComponentsInChildren<LODGroup>(true)
            .Count(item => item.name.StartsWith("StreetTree"));

        private ObjectPanel Row(RoadObjectKind kind) => Get<ObjectPanel>($"{kind}");

        private DoubleField Width => Get<DoubleField>("Width");

        private PopupField<BandKind> Kind => Get<PopupField<BandKind>>("Kind");

        private T Get<T>(string name) where T : VisualElement => _window.rootVisualElement.Q<T>(name);

        private bool IsShown(string name) => Get<VisualElement>(name).style.display.value != DisplayStyle.None;

        private RoadType[] ListedTypes() =>
            Get<ListView>("Types").itemsSource.Cast<RoadType>().ToArray();

        private string[] Names()
        {
            var list = Get<ListView>("Types");
            return Enumerable.Range(0, list.itemsSource.Count).Select(i =>
            {
                VisualElement item = list.makeItem();
                list.bindItem(item, i);
                return ((Label)item).text;
            }).ToArray();
        }

        private int Index(string id) => Array.FindIndex(ListedTypes(), type => type.Id == id);

        private void Click(string name) => Click(Get<Button>(name));

        private static void Click(Button button)
        {
            Assert.That(button.enabledInHierarchy, button.name);
            using (var submit = NavigationSubmitEvent.GetPooled())
            {
                submit.target = button;
                button.SendEvent(submit);
            }
        }

        private void Choose(RoadForm form)
        {
            var forms = Get<ToggleButtonGroup>("Form");
            int index = new[] { RoadForm.Ground, RoadForm.Bridge, RoadForm.Tunnel }.ToList().IndexOf(form);
            forms.value = ToggleButtonGroupState.CreateFromOptions(
                Enumerable.Range(0, 3).Select(i => i == index).ToArray());
        }

        private IEnumerator CopyForTheRoad()
        {
            Click("Copy");
            string id = RoadDrawingSettings.instance.TypeId;
            Component.Edit(editor => RoadEditing.SetType(
                editor, Component.Network.Roads.Select(road => road.Id).ToArray(), id));
            yield return Wait();
        }

        private IEnumerator ClickBand(int index)
        {
            var diagram = Get<SectionDiagram>("Diagram");
            float x = Enumerable.Range(0, (int)diagram.contentRect.width)
                .First(pixel => diagram.BandAt(pixel) == index) + 1;
            using (var press = PointerDownEvent.GetPooled(new Event
            {
                type = EventType.MouseDown, button = 0, mousePosition = diagram.LocalToWorld(new Vector2(x, 20)),
            }))
            {
                press.target = diagram;
                diagram.SendEvent(press);
            }

            yield return WaitFor(() => Get<Label>("Selected").text.StartsWith($"左から{index + 1}番目"));
        }

        private void AssertBands(string names, int selected)
        {
            Assert.That(string.Join(" ", Section.Bands.Select(band => RoadTypeText.Band(band.Kind))), Is.EqualTo(names));
            Assert.That(Get<Label>("Selected").text, Does.StartWith($"左から{selected + 1}番目"));
            Assert.That(Kind.value, Is.EqualTo(Section.Bands[selected].Kind));
        }

        private IEnumerator Wait()
        {
            _window.Repaint();
            yield return null;
            yield return null;
        }

        private IEnumerator WaitForTheTimer()
        {
            double end = EditorApplication.timeSinceStartup + 0.5;
            yield return WaitFor(() => EditorApplication.timeSinceStartup >= end);
        }

        /// <summary>選び直しは、画面の次の更新で起きる。画面を出さない実行では、更新まで何コマかかかる。</summary>
        private IEnumerator WaitFor(Func<bool> isDone)
        {
            double end = EditorApplication.timeSinceStartup + 3;
            while (!isDone() && EditorApplication.timeSinceStartup < end)
            {
                yield return Wait();
            }

            Assert.That(isDone(), "待っても変わらない");
        }
    }
}
