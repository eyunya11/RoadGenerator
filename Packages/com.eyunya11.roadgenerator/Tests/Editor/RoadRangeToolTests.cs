using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using RoadGenerator.Core;
using RoadGenerator.UnityRuntime;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace RoadGenerator.UnityEditorTools.Tests
{
    /// <summary>道路の一部だけを、画面の上で変える操作。X方向に100 mのまっすぐな道路が1本ある。</summary>
    public class RoadRangeToolTests : RoadEditingFixture
    {
        private const float StartX = -20;
        private const float LeftZ = 4.5f;

        private readonly List<IReadOnlyList<RoadMenuItem>> _shown = new List<IReadOnlyList<RoadMenuItem>>();
        private System.Action<IReadOnlyList<RoadMenuItem>> _present;

        private RoadSelection Selected => RoadDrawingTool.Active.Selection;

        private RoadRange Range => Road.Ranges.Single();

        private string Json => JsonUtility.ToJson(Component.Network);

        [SetUp]
        public void PrepareTheRoad()
        {
            Use(Straight());
            _shown.Clear();
            _present = RoadMenu.Present;
            RoadMenu.Present = _shown.Add;
        }

        [TearDown]
        public void RestoreTheMenu() => RoadMenu.Present = _present;

        [Test]
        public void Menu_AddsARangeWhereItWasClicked()
        {
            string before = Json;
            int kerbs = KerbHits(30);
            ChooseAt(new Vector3(30, 0, LeftZ), "縁石なし（左）");

            Assert.That((Range.Kind, Range.Side), Is.EqualTo((RangeKind.NoKerb, RoadSide.Left)));
            Assert.That(Range.Start, Is.EqualTo(45).Within(0.2));
            Assert.That(Range.End, Is.EqualTo(55).Within(0.2));
            Assert.That(Selected.RangeIndex, Is.Zero);
            Assert.That(kerbs, Is.EqualTo(1));
            Assert.That(KerbHits(30), Is.Zero, "縁石が下がる");
            Assert.That(KerbHits(0), Is.EqualTo(1));

            Undo.PerformUndo();
            Assert.That(Json, Is.EqualTo(before));
            Assert.That(Selected.RangeIndex, Is.EqualTo(-1));
        }

        [Test]
        public void PlacingTrees_FillsTheModelsInOneStep()
        {
            Assert.That(Component.Objects, Is.Null);
            ChooseAt(new Vector3(30, 0, LeftZ), "街路樹を置く（左）");
            Assert.That(Component.Objects, Is.Not.Null);
            Component.RebuildAll();
            Assert.That(Trees(), Is.EqualTo(1), "いちばん近い1本が立つ");

            Input.RightClick(new Vector3(30, 0, LeftZ));
            Assert.That(_shown.Last().Any(item => item.Path == "場所ごとの変更/街路樹をなくす（左）"));

            Undo.PerformUndo();
            Component.RebuildAll();
            Assert.That(Component.Objects, Is.Null);
            Assert.That(Road.Ranges, Is.Empty);
            Assert.That(Trees(), Is.Zero);
        }

        [TestCase("街路樹")]
        [TestCase("街灯")]
        public void PlacingObjects_AlwaysShowsOne(string name)
        {
            foreach (float x in new[] { -15, -3.5f, 0, 8, 20, 31, 44, 60, 75 })
            {
                Use(Straight());
                ChooseAt(new Vector3(x, 0, LeftZ), $"{name}を置く（左）");
                Component.RebuildAll();
                Assert.That(Component.GetComponentsInChildren<LODGroup>(true)
                    .Count(item => item.name.StartsWith("Street")), Is.EqualTo(1), $"x = {x}");
            }
        }

        [Test]
        public void AnyEdit_FillsTheModelsWhenTheyAreMissing()
        {
            ChooseAt(new Vector3(0, 0, LeftZ), "縁石なし（左）");
            Assert.That(Component.Objects, Is.Null, "置く物がなければ、何も入れない");

            AddRange(new RoadRange { Start = 0, End = 100, Kind = RangeKind.Objects, IsOn = true });
            ChooseAt(new Vector3(40, 0, LeftZ), "縁石なし（左）");
            Assert.That(Component.Objects, Is.Not.Null);

            Undo.PerformUndo();
            Assert.That(Component.Objects, Is.Null);
        }

        [Test]
        public void DeleteAfterClickingTheList_RemovesOnlyTheRange()
        {
            AddRange(new RoadRange { Start = 20, End = 40, Kind = RangeKind.NoKerb, Side = RoadSide.Left });
            Input.Click(new Vector3(0, 0, 0), EventModifiers.Shift);
            Button row = AddPanel().Q<Button>("Select");
            row.Focus();
            Assert.That(row.focusController.focusedElement, Is.SameAs(row));
            Click(row);
            Assert.That(Selected.RangeIndex, Is.Zero);
            Input.Command("Delete");
            Assert.That(Road.Ranges, Is.Empty);
        }

        [Test]
        public void RemovingTrees_AddsAnOffRange()
        {
            AddRange(new RoadRange { Start = 0, End = 100, Kind = RangeKind.Objects, IsOn = true });
            ChooseAt(new Vector3(30, 0, LeftZ), "街路樹をなくす（左）");
            Assert.That(Road.Ranges, Has.Count.EqualTo(2));
            Assert.That((Road.Ranges[1].IsOn, Road.Ranges[1].Side), Is.EqualTo((false, RoadSide.Left)));
        }

        [Test]
        public void DraggingAnEnd_StretchesTheRange()
        {
            SelectRange(20, 40);
            string before = Json;
            Pull(Handle(false), At(60));
            Assert.That(Json, Is.EqualTo(before), "離すまで変わらない");
            Assert.That(PreviewCount(), Is.EqualTo(1));
            Assert.That(RoadDrawingTool.Active.DragPreview.Network.Roads[0].Ranges[0].End, Is.EqualTo(60));

            Input.Release(At(60), EventModifiers.None);
            AssertNoPreview();
            Assert.That((Range.Start, Range.End), Is.EqualTo((20.0, 60.0)));
            Assert.That(Selected.RangeIndex, Is.Zero, "続けて直せる");

            Undo.PerformUndo();
            Assert.That(Json, Is.EqualTo(before));
        }

        [Test]
        public void DraggingAnEnd_FollowsTheModifiers()
        {
            SelectRange(20, 40);
            Drag(Handle(false), At(50.27f), EventModifiers.None);
            Assert.That(Range.End, Is.EqualTo(50.5));

            Drag(Handle(false), At(60.27f), EventModifiers.Shift);
            Assert.That(Range.End, Is.EqualTo(60.27).Within(0.2));
            Assert.That(Range.End * 2 % 1, Is.Not.Zero, "丸めない");

            double before = Range.End;
            Drag(Handle(false), At((float)before + 16), EventModifiers.Control);
            Assert.That(Range.End, Is.EqualTo(before + 2).Within(0.2), "Ctrlでは1/8だけ動く");
        }

        [Test]
        public void DraggingAnEnd_StopsBeforeTheOther()
        {
            SelectRange(20, 40);
            Drag(Handle(true), At(70), EventModifiers.None);
            Assert.That((Range.Start, Range.End), Is.EqualTo((39.0, 40.0)));
        }

        [Test]
        public void Escape_StopsTheDrag()
        {
            SelectRange(20, 40);
            string before = Json;
            Pull(Handle(false), At(60));
            Input.Key(KeyCode.Escape);
            AssertNoPreview();
            Input.Release(At(60), EventModifiers.None);
            Assert.That(Json, Is.EqualTo(before));
            Assert.That(Selected.RangeIndex, Is.Zero);
        }

        [Test]
        public void ClickingAnEnd_ChangesNothing()
        {
            SelectRange(20, 40);
            string before = Json;
            Input.Click(Handle(false));
            Assert.That(Json, Is.EqualTo(before));
            Assert.That(RoadDrawingTool.Active.Points, Is.Empty, "道路を引き始めない");
            Assert.That(Selected.RangeIndex, Is.Zero);
        }

        [Test]
        public void AnEndOnACorner_IsDraggedInsteadOfTheRoad()
        {
            Use(RoadTestScene.Network(
                RoadTestScene.City, new Vec3(StartX, 0, 0), new Vec3(30, 0, 0), new Vec3(80, 0, 0)));
            AddRange(new RoadRange { Start = 20, End = 50, Kind = RangeKind.CenterLine, Style = LineStyle.Solid });
            Selected.SelectRange(Component.Network, RoadId, 0);
            Drag(new Vector3(30, 0, 0), At(70), EventModifiers.None);

            Assert.That(Range.End, Is.EqualTo(70));
            Assert.That(CornerAt(0), Is.EqualTo(new Vector3(30, 0, 0)));
        }

        [Test]
        public void EndsOnASlope_FollowTheMouse()
        {
            Use(RoadTestScene.Network(RoadTestScene.City, new Vec3(StartX, 0, 0), new Vec3(80, 10, 0)));
            Input.Look(Quaternion.Euler(45, 0, 0), 5);
            AddRange(new RoadRange { Start = 20, End = 40, Kind = RangeKind.NoKerb, Side = RoadSide.Left });
            Selected.SelectRange(Component.Network, RoadId, 0);
            RoadShape shape = Component.Index.Shape(RoadId);
            Vector3 target = RangeEditing.PointAt(shape, 70, Component.Index.HalfWidth(RoadId)).ToVector3();

            Drag(Handle(false), target, EventModifiers.None);

            Assert.That(Range.End, Is.EqualTo(70));
        }

        [Test]
        public void Delete_RemovesTheRangeFirst()
        {
            SelectRange(20, 40);
            Input.Command("Delete");
            Assert.That(Road.Ranges, Is.Empty);
            Assert.That(Selected.RoadIds, Has.Count.EqualTo(1));

            Input.Command("Delete");
            Assert.That(Component.Network.Roads, Is.Empty);
        }

        [TestCase("undo")]
        [TestCase("other")]
        [TestCase("split")]
        public void ChangedSelection_HidesTheEnds(string way)
        {
            RoadNetwork network = Straight();
            RoadTestScene.Add(network, RoadTestScene.City, new Vec3(0, 0, 40), new Vec3(60, 0, 40));
            Use(network);
            AddRange(new RoadRange { Start = 20, End = 40, Kind = RangeKind.CenterLine });
            switch (way)
            {
                case "undo":
                    ChooseAt(new Vector3(60, 0, LeftZ), "縁石なし（左）");
                    Undo.PerformUndo();
                    break;
                case "other":
                    Selected.SelectRange(Component.Network, RoadId, 0);
                    Input.Click(new Vector3(20, 0, 40), EventModifiers.Shift);
                    break;
                case "split":
                    AddRange(new RoadRange { Start = 60, End = 80, Kind = RangeKind.CenterLine });
                    Selected.SelectRange(Component.Network, RoadId, 1);
                    Component.Edit(editor => editor.Split(RoadId, 50));
                    break;
            }

            Input.Repaint();
            Input.Move(new Vector3(20, 0, 0));
            Assert.That(Selected.RangeIndex, Is.EqualTo(-1));
            Assert.That(RangeEditing.HandlesOf(Component.Index, Selected), Is.Empty);
        }

        [Test]
        public void SwappingSides_KeepsTheSameRange()
        {
            RoadType oneSided = StandardRoadTypes.All.Single(type => type.Id == RoadTestScene.City);
            oneSided.Ground.Bands.RemoveAt(0);
            var asset = ScriptableObject.CreateInstance<RoadTypeAsset>();
            asset.Type = oneSided;
            var catalog = ScriptableObject.CreateInstance<RoadTypeCatalog>();
            catalog.Types.Add(asset);
            Component.Types = catalog;
            SelectRange(20, 40);
            float before = Handle(true).x;

            Input.RightClick(new Vector3(30, 0, 0));
            _shown.Last().Single(item => item.Path == "左右を入れ替える").Run();

            Assert.That(Selected.RangeIndex, Is.Zero);
            Assert.That(Range.End, Is.EqualTo(80).Within(1e-6));
            Assert.That(Handle(false).x, Is.EqualTo(before).Within(0.01f), "見えている同じ所に残る");
        }

        [Test]
        public void Panel_ListsTheRangesOfOneRoad()
        {
            RoadNetwork network = Straight();
            RoadTestScene.Add(network, RoadTestScene.City, new Vec3(0, 0, 40), new Vec3(60, 0, 40));
            Use(network);
            AddRange(new RoadRange { Start = 40, End = 95.5, Kind = RangeKind.CenterLine });
            AddRange(new RoadRange { Start = 12, End = 22, Kind = RangeKind.NoKerb, Side = RoadSide.Left });
            Assert.That(IsShown(AddPanel()), Is.False);

            Input.Click(new Vector3(30, 0, 0), EventModifiers.Shift);
            VisualElement panel = AddPanel();
            Assert.That(IsShown(panel));
            Assert.That(
                panel.Query<Button>("Select").ToList().Select(row => row.text),
                Is.EqualTo(new[] { "縁石なし（左） 12.0〜22.0 m", "中央線 40.0〜95.5 m" }));
            Assert.That(IsShown(panel.Q("Edit")), Is.False);

            Click(panel.Q<Button>("Select"));
            Assert.That(Selected.RangeIndex, Is.EqualTo(1), "見える順番ではなく、足した順番の番号");
            Assert.That(IsShown(panel.Q("Edit")));

            Input.Click(new Vector3(20, 0, 40), EventModifiers.Shift);
            Assert.That(IsShown(AddPanel()), Is.False, "2本");
            Input.Click(new Vector3(20, 0, 40), EventModifiers.Shift);
            Input.Click(new Vector3(0, 0, 40), EventModifiers.Shift);
            Assert.That(IsShown(AddPanel()), Is.False, "点も選んだ");
        }

        [Test]
        public void Panel_ShowsOnlyTheFieldsInUse()
        {
            AssertFields(new RoadRange { Kind = RangeKind.NoKerb }, "Side");
            AssertFields(new RoadRange { Kind = RangeKind.CenterLine, Style = LineStyle.Solid }, "Style", "Color");
            AssertFields(new RoadRange { Kind = RangeKind.LaneLine, Style = LineStyle.None }, "Style");
            AssertFields(new RoadRange { Kind = RangeKind.OuterLine, Style = LineStyle.Solid }, "Side", "Style", "Color");
            AssertFields(new RoadRange { Kind = RangeKind.Form, Form = RoadForm.Bridge }, "Form");
            AssertFields(new RoadRange { Kind = RangeKind.Objects }, "Side", "IsOn");

            void AssertFields(RoadRange range, params string[] expected)
            {
                Use(Straight());
                range.End = 50;
                AddRange(range);
                Selected.SelectRange(Component.Network, RoadId, 0);
                VisualElement panel = AddPanel();
                string[] names = { "Side", "Style", "Color", "Form", "IsOn" };
                Assert.That(names.Where(name => IsShown(panel.Q(name))), Is.EqualTo(expected), $"{range.Kind}");
                panel.RemoveFromHierarchy();
            }
        }

        [Test]
        public void Panel_EditsTheSelectedRange()
        {
            SelectRange(20, 40);
            string before = Json;
            VisualElement panel = AddPanel();
            var start = panel.Q<DoubleField>("Start");
            start.value = 30;
            Assert.That(Range.Start, Is.EqualTo(30));
            Undo.PerformUndo();
            Assert.That(Json, Is.EqualTo(before));

            start.value = 60;
            Assert.That(Range.Start, Is.EqualTo(39));
            Assert.That(start.value, Is.EqualTo(39), "直した数字を見せる");
            start.value = double.NaN;
            Assert.That(Range.Start, Is.EqualTo(39));
            panel.Q<DoubleField>("End").value = 70.3;
            Assert.That(Range.End, Is.EqualTo(70.3), "打った数字は丸めない");
            panel.Q<PopupField<RoadSide>>("Side").value = RoadSide.Both;
            Assert.That(Range.Side, Is.EqualTo(RoadSide.Both));
            Assert.That(Selected.RangeIndex, Is.Zero);
            Assert.That(panel.Q<Button>("Select").text, Is.EqualTo("縁石なし（両側） 39.0〜70.3 m"));
        }

        [Test]
        public void Panel_ChangesTheLineTheFormAndTheObjects()
        {
            Select(new RoadRange { End = 50, Kind = RangeKind.CenterLine, Style = LineStyle.Solid });
            VisualElement panel = AddPanel();
            panel.Q<PopupField<LineStyle>>("Style").value = LineStyle.Dashed;
            panel.Q<PopupField<LineColor>>("Color").value = LineColor.Orange;
            Assert.That((Range.Style, Range.Color), Is.EqualTo((LineStyle.Dashed, LineColor.Orange)));

            Select(new RoadRange { End = 50, Kind = RangeKind.Form, Form = RoadForm.Bridge });
            var form = AddPanel().Q<PopupField<RoadForm>>("Form");
            Assert.That(form.choices, Is.EqualTo(new[] { RoadForm.Ground, RoadForm.Bridge, RoadForm.Tunnel }));
            form.value = RoadForm.Tunnel;
            Assert.That(Range.Form, Is.EqualTo(RoadForm.Tunnel));

            Select(new RoadRange { End = 50, Kind = RangeKind.Objects });
            AddPanel().Q<PopupField<bool>>("IsOn").value = true;
            Assert.That(Range.IsOn);
            Assert.That(Component.Objects, Is.Not.Null, "「あり」にしたら、すぐ見える");

            void Select(RoadRange range)
            {
                Use(Straight());
                AddRange(range);
                Selected.SelectRange(Component.Network, RoadId, 0);
            }
        }

        [Test]
        public void Panel_RemovesTheRowThatWasClicked()
        {
            AddRange(new RoadRange { Start = 60, End = 80, Kind = RangeKind.CenterLine });
            AddRange(new RoadRange { Start = 20, End = 40, Kind = RangeKind.NoKerb });
            Selected.SelectRoad(Component.Network, RoadId);
            Click(AddPanel().Query<Button>("Remove").ToList()[1]);
            Assert.That(Range.Kind, Is.EqualTo(RangeKind.NoKerb));
            Undo.PerformUndo();
            Assert.That(Road.Ranges, Has.Count.EqualTo(2));
        }

        [Test]
        public void Panel_AddsInTheMiddleOfTheRoad()
        {
            Selected.SelectRoad(Component.Network, RoadId);
            Click(AddPanel().Q<Button>("Add"));
            Assert.That(_shown.Last().Select(item => item.Path), Is.EqualTo(new[]
            {
                "縁石なし（両側）", "歩道なし（両側）", "中央線を変える", "車線の境界線を変える", "外側線を変える（両側）",
                "地面・高架・トンネルを変える", "街路樹を置く（両側）", "街灯を置く（両側）",
            }));
            _shown.Last()[0].Run();
            Assert.That((Range.Start, Range.End, Range.Side), Is.EqualTo((45.0, 55.0, RoadSide.Both)));
            Assert.That(Selected.RangeIndex, Is.Zero);
        }

        [UnityTest]
        public IEnumerator Panel_KeepsWhatIsBeingTyped()
        {
            SelectRange(20, 40);
            VisualElement panel = AddPanel();
            var start = panel.Q<DoubleField>("Start");
            yield return null;
            start.Focus();
            var typed = (INotifyValueChanged<string>)start.Q<TextElement>(className: "unity-text-element--inner-input-field-component");
            typed.value = "2";
            Assert.That(start.text, Is.EqualTo("2"));
            Assert.That(start.value, Is.EqualTo(20), "まだ決まっていない");

            panel.Q<DoubleField>("End").value = 200;
            Assert.That(Range.End, Is.EqualTo(100));
            Assert.That(start.text, Is.EqualTo("2"));

            Button row = panel.Q<Button>("Select");
            Click(row);
            Assert.That(panel.Q<Button>("Select"), Is.SameAs(row), "押している途中のボタンを作り直さない");
        }

        [UnityTest]
        public IEnumerator EscapeAfterAdding_ClearsTheSelection()
        {
            Selected.SelectRoad(Component.Network, RoadId);
            Button add = null;
            yield return WaitForOverlay("Add", found => add = (Button)found);
            Input.Click(add);
            Assert.That(_shown, Has.Count.EqualTo(1), "本物のクリックが届いた");
            _shown.Last()[0].Run();
            Assert.That(Selected.RangeIndex, Is.Zero);

            Input.Key(KeyCode.Escape);
            Assert.That(Selected.IsEmpty);
        }

        [UnityTest]
        public IEnumerator ClickingANumber_KeepsTheFocus()
        {
            SelectRange(20, 40);
            VisualElement start = null;
            yield return WaitForOverlay("Start", found => start = found);
            Input.Click(start.Q("unity-text-input"));
            Assert.That(start.focusController.focusedElement, Is.SameAs(start), "続けて数字を打てる");
        }

        [Test]
        public void SelectingARow_StopsThePreviewOfASlope()
        {
            AddRange(new RoadRange { Start = 20, End = 40, Kind = RangeKind.NoKerb });
            Selected.SelectRoad(Component.Network, RoadId);
            RoadDrawingTool.Active.Tidier.Begin(TidyKind.Slope);
            Click(AddPanel().Q<Button>("Select"));
            Assert.That(RoadDrawingTool.Active.Tidier.Kind, Is.Null);
            AssertNoPreview();
            Assert.That(Selected.RangeIndex, Is.Zero);
        }

        [Test]
        public void NewerNetwork_CannotBeChanged()
        {
            SelectRange(20, 40);
            Vector3 end = Handle(false);
            Input.RightClick(new Vector3(60, 0, LeftZ));
            RoadMenuItem add = _shown.Last().Single(item => item.Path == "場所ごとの変更/縁石なし（左）");
            VisualElement panel = AddPanel();
            Component.Network.Version = RoadNetwork.CurrentVersion + 1;
            string before = Json;

            add.Run();
            panel.Q<DoubleField>("Start").value = 30;
            Click(panel.Q<Button>("Remove"));
            Input.Command("Delete");
            Drag(end, At(60), EventModifiers.None);

            Assert.That(Json, Is.EqualTo(before));
        }

        [Test]
        public void PanelWithoutATool_IsHidden() => Assert.That(IsShown(RangePanel.Create(() => null)), Is.False);

        private static RoadNetwork Straight() => RoadTestScene.Network(
            RoadTestScene.City, new Vec3(StartX, 0, 0), new Vec3(80, 0, 0));

        /// <summary>始点からの距離で決めた、中心線の上の点。</summary>
        private static Vector3 At(float distance) => new Vector3(StartX + distance, 0, 0);

        private static bool IsShown(VisualElement element) => element.style.display.value != DisplayStyle.None;

        private static void Click(Button button)
        {
            using (var submit = NavigationSubmitEvent.GetPooled())
            {
                submit.target = button;
                button.SendEvent(submit);
            }
        }

        /// <summary>Sceneに出ている本物の欄の部品が、並び終わるまで待つ。AddPanel で足した欄は見ない。</summary>
        private IEnumerator WaitForOverlay(string name, System.Action<VisualElement> use)
        {
            for (int i = 0; i < 100; i++)
            {
                VisualElement found = Input.View.rootVisualElement.panel.visualTree.Q("道路を引く")?.Q(name);
                if (found != null && found.worldBound.width > 0 && found.worldBound.height > 0)
                {
                    use(found);
                    yield break;
                }

                Input.Repaint();
                yield return null;
            }

            Assert.Fail($"欄に {name} が出ない");
        }

        private void AddRange(RoadRange range) => Component.Edit(editor => editor.AddRange(RoadId, range));

        /// <summary>左の縁石をなくした範囲を足して選ぶ。</summary>
        private void SelectRange(double start, double end)
        {
            AddRange(new RoadRange { Start = start, End = end, Kind = RangeKind.NoKerb, Side = RoadSide.Left });
            Selected.SelectRange(Component.Network, RoadId, Road.Ranges.Count - 1);
        }

        private Vector3 Handle(bool isStart) => RangeEditing.HandlesOf(Component.Index, Selected)
            .Single(handle => handle.IsStart == isStart).Position.ToVector3();

        private void ChooseAt(Vector3 place, string name)
        {
            Input.RightClick(place);
            _shown.Last().Single(item => item.Path == $"場所ごとの変更/{name}").Run();
        }

        /// <summary>左の縁石の上から下へ調べて、10 cmより高い面に当たった数。</summary>
        private int KerbHits(float x)
        {
            Component.RebuildAll();
            Physics.SyncTransforms();
            var ray = new Ray(new Vector3(x, 10, 3.57f), Vector3.down);
            return Physics.RaycastAll(ray).Count(hit => hit.point.y > 0.1f);
        }

        private int Trees() => Component.GetComponentsInChildren<Transform>(true)
            .Count(item => item.name.StartsWith("StreetTree") && item.GetComponent<LODGroup>() != null);

        /// <summary>入力欄の変更は、画面に付いているときだけ伝わる。</summary>
        private VisualElement AddPanel()
        {
            VisualElement panel = RangePanel.Create(() => RoadDrawingTool.Active);
            Input.View.rootVisualElement.Add(panel);
            return panel;
        }
    }
}
