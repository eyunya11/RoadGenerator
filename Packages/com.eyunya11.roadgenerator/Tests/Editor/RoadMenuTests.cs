using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using RoadGenerator.Core;
using RoadGenerator.UnityRuntime;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace RoadGenerator.UnityEditorTools.Tests
{
    public class RoadMenuTests : RoadEditingFixture
    {
        private static readonly Vector3 OnSecond = new Vector3(6, 0, 50);

        private readonly List<IReadOnlyList<RoadMenuItem>> _shown = new List<IReadOnlyList<RoadMenuItem>>();
        private System.Action<IReadOnlyList<RoadMenuItem>> _present;

        private RoadSelection Selected => RoadDrawingTool.Active.Selection;

        private Road Second => Component.Network.Roads[1];

        [SetUp]
        public void ReplaceTheMenu()
        {
            RoadNetwork network = Bent();
            RoadTestScene.Add(network, "rural-narrow", new Vec3(0, 0, 50), new Vec3(40, 0, 50), new Vec3(40, 0, 80));
            Use(network);
            _shown.Clear();
            _present = RoadMenu.Present;
            RoadMenu.Present = _shown.Add;
        }

        [TearDown]
        public void RestoreTheMenu() => RoadMenu.Present = _present;

        [Test]
        public void Road_OffersItsTypeAndDeleting()
        {
            string[] paths = Open(OnSecond).Select(item => item.Path)
                .Where(path => !path.StartsWith("場所ごとの変更/")).ToArray();

            Assert.That(Selected.RoadIds, Is.EquivalentTo(new[] { Second.Id }));
            Assert.That(paths.Where(path => !path.StartsWith("種類/")), Is.EqualTo(
                new[] { "横断歩道を付ける", "左右を入れ替える", "ここで分ける", "道路を消す" }));
            Assert.That(Item("左右を入れ替える").IsEnabled, Is.False);
            Assert.That(paths.Count(path => path.StartsWith("種類/")), Is.EqualTo(StandardRoadTypes.All.Count));
            Assert.That(
                _shown[0].Single(item => item.IsChecked).Path, Is.EqualTo("種類/田舎の細い道"));
        }

        [Test]
        public void Corner_OffersItsRadius()
        {
            string[] paths = Open(Corner).Select(item => item.Path)
                .Where(path => !path.StartsWith("種類/")).ToArray();

            Assert.That(paths, Is.EqualTo(new[]
            {
                "左右を入れ替える", "半径/いつも最大", "半径/10 m", "半径/15 m", "半径/20 m", "半径/30 m", "半径/50 m", "半径/100 m",
                "カーブを細かく直す", "角を消す", "道路を消す",
            }));
            Assert.That(Item("半径/いつも最大").IsChecked);
            Assert.That(Selected.Points.Single(), Is.EqualTo(RoadPointId.Corner(RoadId, 0)));
        }

        [Test]
        public void SwappingSides_MovesTheSidewalk()
        {
            UseOneSidedType();
            float before = Bottom();

            RoadMenuItem item = OpenAndFind(new Vector3(20, 0, 0), "左右を入れ替える");
            Assert.That(item.IsEnabled);
            item.Run();
            Assert.That(Bottom(), Is.EqualTo(before + 2).Within(1e-3), "右（-Z側）の歩道がなくなる");
            Undo.PerformUndo();
            Component.RebuildAll();
            Assert.That(Bottom(), Is.EqualTo(before).Within(1e-3));

            float Bottom() => RoadTestScene.Road(Component, RoadId)
                .GetComponentsInChildren<MeshRenderer>(true).Min(mesh => mesh.bounds.min.z);
        }

        [Test]
        public void SwappingSides_LeavesNoWrongCornerSelected()
        {
            // 輪では、向きを逆にしても始点が変わらない。
            Use(RoadTestScene.Network(
                RoadTestScene.City, new Vec3(0, 0, 0), new Vec3(70, 0, 0), new Vec3(70, 0, 45), new Vec3(0, 0, 45),
                new Vec3(0, 0, 0)));
            UseOneSidedType();
            OpenAndFind(new Vector3(70, 0, 0), "左右を入れ替える").Run();
            Assert.That(Road.Corners[2].Position.X, Is.EqualTo(70));
            Assert.That(Selected.Points, Is.Empty);
        }

        private void UseOneSidedType()
        {
            RoadType oneSided = StandardRoadTypes.All.Single(type => type.Id == RoadTestScene.City);
            oneSided.Ground.Bands.RemoveAt(0);
            var asset = ScriptableObject.CreateInstance<RoadTypeAsset>();
            asset.Type = oneSided;
            var catalog = ScriptableObject.CreateInstance<RoadTypeCatalog>();
            catalog.Types.Add(asset);
            Component.Types = catalog;
        }

        [Test]
        public void Curve_OffersTheSameAsItsCornerAndSplitting()
        {
            string[] corner = Open(Corner).Select(item => item.Path).ToArray();
            string[] curve = Open(Middle()).Select(item => item.Path).ToArray();
            Assert.That(
                curve.Except(corner).Where(path => !path.StartsWith("場所ごとの変更/")),
                Is.EqualTo(new[] { "横断歩道を付ける", "ここで分ける" }));
            Assert.That(corner.Any(path => path.StartsWith("場所ごとの変更/")), Is.False);
            Assert.That(corner.Except(curve), Is.Empty);
        }

        [Test]
        public void Split_SelectsTheNewEndAndCanBeUndone([Values] bool isOnCurve)
        {
            string before = JsonUtility.ToJson(Component.Network);
            double length = Length();
            Vector3 place = isOnCurve ? Middle() : new Vector3(6, 0, 0);
            OpenAndFind(place, "ここで分ける").Run();

            Assert.That(Component.Network.Roads, Has.Count.EqualTo(3));
            Assert.That(Selected.Points.Single(), Is.EqualTo(RoadPointId.Node(Road.EndNodeId)));
            AssertNear(NodeAt(Road.EndNodeId), place);
            Assert.That(
                Length() + Component.Index.Shape(Component.Network.Roads[2].Id).Length,
                Is.EqualTo(length).Within(0.01));

            Undo.PerformUndo();
            Assert.That(JsonUtility.ToJson(Component.Network), Is.EqualTo(before));
        }

        [Test]
        public void FreeCurve_CannotBeSplit()
        {
            Component.Edit(editor => RoadEditing.BeginFree(editor, RoadPointId.Corner(RoadId, 0)));
            Assert.That(
                Open(Middle()).Any(item => item.Path == "ここで分ける" || item.Path.StartsWith("場所ごとの変更/")),
                Is.False);
        }

        [Test]
        public void Ranges_AreOfferedForTheClickedSide()
        {
            Assert.That(RangeItems(new Vector3(6, 0, 4.5f)), Is.EqualTo(new[]
            {
                ("縁石なし（左）", true), ("歩道なし（左）", true), ("中央線を変える", true), ("車線の境界線を変える", false),
                ("外側線を変える（左）", true), ("地面・高架・トンネルを変える", true), ("街路樹を置く（左）", true),
                ("街灯を置く（左）", true),
            }));

            // 田舎の細い道には、歩道も線もない。
            (string Name, bool IsEnabled)[] rural = RangeItems(OnSecond + Vector3.back);
            Assert.That(
                rural.Where(item => item.IsEnabled).Select(item => item.Name),
                Is.EqualTo(new[] { "地面・高架・トンネルを変える", "街路樹を置く（右）", "街灯を置く（右）" }));

            (string, bool)[] RangeItems(Vector3 place) => Open(place)
                .Where(item => item.Path.StartsWith("場所ごとの変更/"))
                .Select(item => (item.Path.Substring("場所ごとの変更/".Length), item.IsEnabled)).ToArray();
        }

        [Test]
        public void SplitEnd_CanBeJoinedAgain()
        {
            OpenAndFind(new Vector3(6, 0, 0), "ここで分ける").Run();
            OpenAndFind(new Vector3(6, 0, 0), "1本につなぐ").Run();
            Assert.That(Component.Network.Roads, Has.Count.EqualTo(2));
            Assert.That(Road.Corners, Has.Count.EqualTo(1));
        }

        [Test]
        public void DifferentTypes_CannotBeJoined()
        {
            Component.Edit(editor =>
                editor.AddRoad("residential", new[] { new Vec3(50, 0, 40), new Vec3(90, 0, 40) }));
            Assert.That(OpenAndFind(new Vector3(50.8f, 0, 40), "1本につなぐ").IsEnabled, Is.False);
        }

        [Test]
        public void Radius_IsSetAndUndone()
        {
            Open(Corner);
            Item("半径/20 m").Run();
            Assert.That((Road.Corners[0].Mode, Road.Corners[0].Radius), Is.EqualTo((CornerMode.Fixed, 20.0)));
            Open(Corner);
            Assert.That(Item("半径/20 m").IsChecked);
            Item("半径/いつも最大").Run();
            Assert.That(Road.Corners[0].Mode, Is.EqualTo(CornerMode.Largest));

            Undo.PerformUndo();
            Assert.That(Road.Corners[0].Mode, Is.EqualTo(CornerMode.Fixed));
        }

        [Test]
        public void Type_ChangesEverySelectedRoad()
        {
            Input.Click(new Vector3(8, 0, 0), EventModifiers.Shift);
            Input.Click(OnSecond, EventModifiers.Shift);
            string before = JsonUtility.ToJson(Component.Network);
            Open(OnSecond);
            Item("種類/都会の大通り").Run();

            Assert.That(Component.Network.Roads.Select(road => road.TypeId), Is.All.EqualTo("city-avenue"));
            Undo.PerformUndo();
            Assert.That(JsonUtility.ToJson(Component.Network), Is.EqualTo(before));
        }

        [Test]
        public void SlashInATypeName_StaysOneItem()
        {
            var catalog = ScriptableObject.CreateInstance<RoadTypeCatalog>();
            foreach (RoadType type in StandardRoadTypes.All)
            {
                var asset = ScriptableObject.CreateInstance<RoadTypeAsset>();
                asset.Type = type;
                type.Name += " 1/2";
                catalog.Types.Add(asset);
            }

            Component.Types = catalog;
            Open(OnSecond);

            string[] types = _shown[0].Select(item => item.Path).Where(path => path.StartsWith("種類/")).ToArray();
            Assert.That(types, Has.Length.EqualTo(catalog.Types.Count));
            Assert.That(types.All(path => path.Count(letter => letter == '/') == 1));
        }

        [Test]
        public void FreeCurve_StartsMovesAndEnds()
        {
            double length = Length();
            Open(Corner);
            Item("カーブを細かく直す").Run();
            Assert.That(Road.Corners[0].Mode, Is.EqualTo(CornerMode.Free));
            Assert.That(Length(), Is.EqualTo(length).Within(0.01));

            RoadGrip[] handles = RoadGripFinder.GripsOf(Component.Index, RoadId, Selected)
                .Where(grip => grip.Kind >= GripKind.FreeStart).ToArray();
            Assert.That(handles, Has.Length.EqualTo(4));
            Vector3 end = handles.Single(grip => grip.Kind == GripKind.FreeEnd).Position.ToVector3();
            Drag(end, end + new Vector3(0, 0, -15), EventModifiers.None);
            Assert.That(Length(), Is.Not.EqualTo(length).Within(0.05));
            Assert.That(Selected.Points.Single(), Is.EqualTo(RoadPointId.Corner(RoadId, 0)));

            Open(Corner);
            Assert.That(_shown.Last().Any(item => item.Path == "カーブを細かく直す"), Is.False);
            Item("元のカーブに戻す").Run();
            Assert.That(Road.Corners[0].Mode, Is.EqualTo(CornerMode.Largest));
            Assert.That(Length(), Is.EqualTo(length).Within(1e-6));
        }

        [Test]
        public void StraightCorner_CannotBeEditedFinely()
        {
            Component.Edit(editor => editor.MoveCorner(RoadId, 0, new Vec3(25, 0, 20)));
            Open(new Vector3(25, 0, 20));

            Assert.That(Item("カーブを細かく直す").IsEnabled, Is.False);
        }

        [Test]
        public void ClosedLoop_CanBeOpened()
        {
            Use(RoadTestScene.Network(
                RoadTestScene.City, new Vec3(0, 0, 0), new Vec3(50, 0, 0), new Vec3(50, 0, 40), new Vec3(0, 0, 40)));
            Component.Edit(editor => editor.MovePoints(
                new[] { RoadPointId.Node(Road.EndNodeId) }, new Vec3(0, 0, -40)));
            Component.Edit(editor => editor.JoinEnd(Road.EndNodeId));
            Assert.That(Road.StartNodeId, Is.EqualTo(Road.EndNodeId));

            RoadMenuItem detach = OpenAndFind(Vector3.zero, "切り離す");
            Assert.That(detach.IsEnabled);
            detach.Run();
            Assert.That(Road.StartNodeId, Is.Not.EqualTo(Road.EndNodeId));
        }

        [Test]
        public void SharedEnd_IsDetachedAndCanBePulledAway()
        {
            Assert.That(OpenAndFind(new Vector3(0.5f, 0, 0), "切り離す").IsEnabled, Is.False);

            Component.Edit(editor =>
                editor.AddRoad("residential", new[] { new Vec3(50, 0, 40), new Vec3(90, 0, 40) }));
            Road neighbour = Component.Network.Roads[2];
            Assert.That(neighbour.StartNodeId, Is.EqualTo(Road.EndNodeId));

            OpenAndFind(new Vector3(50.8f, 0, 40), "切り離す").Run();
            Assert.That(neighbour.StartNodeId, Is.Not.EqualTo(Road.EndNodeId));
            Assert.That(NodeAt(Road.EndNodeId), Is.EqualTo(End));

            Drag(End, new Vector3(60, 0, 25), EventModifiers.Shift);
            AssertNear(NodeAt(neighbour.StartNodeId), new Vector3(60, 0, 25));
            Assert.That(NodeAt(Road.EndNodeId), Is.EqualTo(End));
        }

        [Test]
        public void SharedEnd_DeletesOnlyTheClickedRoad()
        {
            Component.Edit(editor =>
                editor.AddRoad("residential", new[] { new Vec3(50, 0, 40), new Vec3(90, 0, 40) }));
            OpenAndFind(new Vector3(50.8f, 0, 40), "道路を消す").Run();

            Assert.That(
                Component.Network.Roads.Select(road => road.TypeId),
                Is.EqualTo(new[] { RoadTestScene.City, "rural-narrow" }));
        }

        [Test]
        public void DeletingACorner_LeavesTheRoad()
        {
            OpenAndFind(Corner, "角を消す").Run();
            Assert.That(Road.Corners, Is.Empty);

            OpenAndFind(OnSecond, "道路を消す").Run();
            Assert.That(Component.Network.Roads, Has.Count.EqualTo(1));
            Assert.That(Selected.IsEmpty);
        }

        [Test]
        public void Menu_OpensOnlyOnAStillClickOnARoad()
        {
            Input.RightClick(OnSecond);
            Assert.That(_shown, Has.Count.EqualTo(1));

            Input.RightClick(new Vector3(-20, 0, 20));
            Vector2 from = Input.PositionOf(OnSecond);
            Input.Drag(from, from + new Vector2(30, 0), 1);
            Assert.That(_shown, Has.Count.EqualTo(1));

            Input.Click(new Vector3(-20, 0, 20));
            Input.Click(new Vector3(-20, 0, 60));
            Input.RightClick(OnSecond);
            Assert.That(_shown, Has.Count.EqualTo(1));
            Assert.That(Component.Network.Roads, Has.Count.EqualTo(3));
        }

        [Test]
        public void Panel_ShowsTheSelection()
        {
            VisualElement panel = AddPanel();
            Assert.That(panel.style.display.value, Is.EqualTo(DisplayStyle.None));

            Input.Click(new Vector3(8, 0, 0), EventModifiers.Shift);
            Input.Click(OnSecond, EventModifiers.Shift);
            Input.Click(new Vector3(40, 0, 50), EventModifiers.Shift);
            panel = AddPanel();
            Assert.That(panel.style.display.value, Is.EqualTo(DisplayStyle.Flex));
            Assert.That(panel.Q<Label>().text, Is.EqualTo("道路 2本、点 1つ"));

            var types = panel.Q<PopupField<string>>();
            Assert.That(types.choices, Is.EqualTo(new[] { "", RoadTestScene.City, "rural-narrow" }));
            types.value = "rural-narrow";
            Assert.That(Selected.RoadIds, Is.EquivalentTo(new[] { Second.Id }));
        }

        [Test]
        public void Panel_SetsTheRadiusOfEveryCorner()
        {
            Input.Click(Corner, EventModifiers.Shift);
            Input.Click(new Vector3(40, 0, 50), EventModifiers.Shift);
            VisualElement panel = AddPanel();
            var radius = panel.Q<DoubleField>();
            Assert.That(radius.showMixedValue);

            radius.value = 20;
            Assert.That(Radii(), Is.All.EqualTo((CornerMode.Fixed, 20.0)));
            Assert.That(radius.showMixedValue, Is.False);

            foreach (double wrong in new[] { 0, -3, double.NaN })
            {
                radius.value = wrong;
                Assert.That(Radii(), Is.All.EqualTo((CornerMode.Fixed, 20.0)), $"{wrong}");
            }

            Undo.PerformUndo();
            Assert.That(Radii().Select(corner => corner.Item1), Is.All.EqualTo(CornerMode.Largest));

            (CornerMode, double)[] Radii() => Component.Network.Roads
                .Select(road => (road.Corners[0].Mode, road.Corners[0].Radius)).ToArray();
        }

        [Test]
        public void PanelWithoutATool_IsHidden() => Assert.That(
            SelectionPanel.Create(() => null).style.display.value, Is.EqualTo(DisplayStyle.None));

        /// <summary>入力欄の変更は、画面に付いているときだけ伝わる。</summary>
        private VisualElement AddPanel()
        {
            VisualElement panel = SelectionPanel.Create(() => RoadDrawingTool.Active);
            Input.View.rootVisualElement.Add(panel);
            return panel;
        }

        private IReadOnlyList<RoadMenuItem> Open(Vector3 position)
        {
            Input.RightClick(position);
            return _shown.Last();
        }

        private RoadMenuItem Item(string path) => _shown.Last().Single(item => item.Path == path);

        private RoadMenuItem OpenAndFind(Vector3 position, string path)
        {
            Open(position);
            return Item(path);
        }

        private double Length() => Component.Index.Shape(RoadId).Length;
    }
}
