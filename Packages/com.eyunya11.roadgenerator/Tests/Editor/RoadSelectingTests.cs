using System.Linq;
using NUnit.Framework;
using RoadGenerator.Core;
using RoadGenerator.UnityRuntime;
using UnityEditor;
using UnityEditor.EditorTools;
using UnityEngine;

namespace RoadGenerator.UnityEditorTools.Tests
{
    public class RoadSelectingTests : RoadEditingFixture
    {
        private static readonly Vector3 OnSecond = new Vector3(20, 0, 50);

        private RoadSelection Selected => RoadDrawingTool.Active.Selection;

        private int SecondId => Component.Network.Roads[1].Id;

        [SetUp]
        public void AddSecondRoad()
        {
            RoadNetwork network = Bent();
            RoadTestScene.Add(network, RoadTestScene.City, new Vec3(0, 0, 50), new Vec3(40, 0, 50), new Vec3(40, 0, 80));
            Use(network);
        }

        [Test]
        public void ShiftClick_AddsAndRemovesRoads()
        {
            Input.Click(new Vector3(8, 0, 0), EventModifiers.Shift);
            Input.Click(OnSecond, EventModifiers.Shift);
            Assert.That(Selected.RoadIds, Is.EquivalentTo(new[] { RoadId, SecondId }));

            Input.Click(OnSecond, EventModifiers.Shift);
            Assert.That(Selected.RoadIds, Is.EquivalentTo(new[] { RoadId }));
            Assert.That(RoadDrawingTool.Active.Points, Is.Empty);
        }

        [Test]
        public void ShiftClickOnAnEnd_SelectsIt()
        {
            Input.Click(new Vector3(0.5f, 0, 0), EventModifiers.Shift);
            Assert.That(Selected.Points.Single(), Is.EqualTo(RoadPointId.Node(Road.StartNodeId)));
        }

        [Test]
        public void ClickOnACorner_SelectsOnlyThatCorner()
        {
            Input.Click(Corner);
            Assert.That(Selected.Points.Single(), Is.EqualTo(RoadPointId.Corner(RoadId, 0)));

            Input.Click(new Vector3(40, 0, 50));
            Assert.That(Selected.Points.Single(), Is.EqualTo(RoadPointId.Corner(SecondId, 0)));
            Assert.That(RoadDrawingTool.Active.Points, Is.Empty);
        }

        [Test]
        public void ShiftBesideAnEnd_StillDrawsWithoutSnapping()
        {
            Input.Click(new Vector3(-0.5f, 0, 0), EventModifiers.Shift);

            Assert.That(Selected.IsEmpty);
            Assert.That(RoadDrawingTool.Active.Points, Has.Count.EqualTo(1));
            Assert.That(RoadDrawingTool.Active.Points[0].X, Is.LessThan(-0.2));
        }

        [Test]
        public void ShiftDrag_SelectsWhatIsInside()
        {
            string before = JsonUtility.ToJson(Component.Network);
            PullBox(new Vector3(60, 0, -20), new Vector3(30, 0, 60));
            Input.Release(new Vector3(30, 0, 60), EventModifiers.Shift);
            AssertThreePoints();

            // 道路の上から始めても、つかまない。
            Selected.Clear();
            PullBox(new Vector3(20, 0, 50.5f), new Vector3(60, 0, -20));
            Input.Release(new Vector3(60, 0, -20), EventModifiers.None);
            AssertThreePoints();
            Assert.That(JsonUtility.ToJson(Component.Network), Is.EqualTo(before));
            Assert.That(RoadDrawingTool.Active.Points, Is.Empty);

            void AssertThreePoints() => Assert.That(Selected.Points, Is.EquivalentTo(new[]
            {
                RoadPointId.Corner(RoadId, 0), RoadPointId.Node(Road.EndNodeId), RoadPointId.Corner(SecondId, 0),
            }));
        }

        [Test]
        public void PointsBehindTheCamera_AreNotSelected()
        {
            RoadNetwork network = RoadTestScene.Network(
                RoadTestScene.City, new Vec3(20, 0, 60), new Vec3(60, 0, 60));
            RoadTestScene.Add(network, RoadTestScene.City, new Vec3(20, 0, -900), new Vec3(60, 0, -900));
            Use(network);
            Input.Look(Quaternion.Euler(15, 0, 0));
            var corner = new Vector2(Input.View.position.width - 20, Input.View.position.height - 40);
            Input.Press(new Vector2(10, 10), EventModifiers.Shift);
            Input.Pull(corner, EventModifiers.Shift);
            Input.Release(corner, EventModifiers.Shift);

            Assert.That(Selected.RoadIds, Is.EquivalentTo(new[] { RoadId }));
            Assert.That(Selected.Points, Is.Empty);
        }

        [Test]
        public void DraggingOneOfMany_MovesThemAll()
        {
            Input.Click(new Vector3(8, 0, 0), EventModifiers.Shift);
            Input.Click(OnSecond, EventModifiers.Shift);
            string before = JsonUtility.ToJson(Component.Network);
            Drag(OnSecond, OnSecond + new Vector3(12, 0, -6), EventModifiers.None);

            AssertNear(CornerAt(0), Corner + new Vector3(12, 0, -6));
            AssertNear(Component.Network.Roads[1].Corners[0].Position.ToVector3(), new Vector3(52, 0, 44));
            Assert.That(Selected.RoadIds, Has.Count.EqualTo(2));

            Undo.PerformUndo();
            Assert.That(JsonUtility.ToJson(Component.Network), Is.EqualTo(before));
        }

        [TestCase("SoftDelete")]
        [TestCase("Delete")]
        public void Delete_RemovesOnlyTheSelection(string command)
        {
            Input.Click(Corner, EventModifiers.Shift);
            Input.Click(OnSecond, EventModifiers.Shift);
            string before = JsonUtility.ToJson(Component.Network);
            Input.Command(command);

            Assert.That(Component != null);
            Assert.That(Component.Network.Roads, Has.Count.EqualTo(1));
            Assert.That(Road.Corners, Is.Empty);
            Assert.That(Selected.IsEmpty);

            Undo.PerformUndo();
            Assert.That(JsonUtility.ToJson(Component.Network), Is.EqualTo(before));
        }

        [TestCase("nothing")]
        [TestCase("end")]
        [TestCase("drawing")]
        public void Delete_NeverRemovesTheNetwork(string selected)
        {
            string before = JsonUtility.ToJson(Component.Network);
            switch (selected)
            {
                case "end":
                    Input.Click(new Vector3(0.5f, 0, 0), EventModifiers.Shift);
                    break;
                case "drawing":
                    Input.Click(new Vector3(-20, 0, 30));
                    break;
            }

            Input.Command("SoftDelete");
            Input.Command("Delete");
            Input.Command("Cut");

            Assert.That(Component != null);
            Assert.That(JsonUtility.ToJson(Component.Network), Is.EqualTo(before));
        }

        [Test]
        public void PageUp_LiftsTheSelection()
        {
            Input.Click(Corner);
            Input.Key(KeyCode.PageUp);
            Assert.That(CornerAt(0).y, Is.EqualTo(0.1f).Within(1e-5f));
            Input.Key(KeyCode.PageUp, EventModifiers.Shift);
            Assert.That(CornerAt(0).y, Is.EqualTo(1.1f).Within(1e-5f));
            Input.Key(KeyCode.PageDown, EventModifiers.Control);
            Assert.That(CornerAt(0).y, Is.EqualTo(1.09f).Within(1e-5f));
            Assert.That(RoadDrawingSettings.instance.HeightOffset, Is.Zero);

            Undo.PerformUndo();
            Assert.That(CornerAt(0).y, Is.EqualTo(1.1f).Within(1e-5f));
        }

        [Test]
        public void PageUpWithoutASelection_ChangesTheNextRoad()
        {
            string before = JsonUtility.ToJson(Component.Network);
            Input.Key(KeyCode.PageUp);

            Assert.That(RoadDrawingSettings.instance.HeightOffset, Is.EqualTo(1));
            Assert.That(JsonUtility.ToJson(Component.Network), Is.EqualTo(before));
        }

        [Test]
        public void UndoThatChangesTheCorners_DropsThem()
        {
            Drag(new Vector3(8, 0, 0), new Vector3(8, 0, 10), EventModifiers.Shift);
            Assert.That(Road.Corners, Has.Count.EqualTo(2));
            Input.Click(Corner);
            Assert.That(Selected.Points.Single(), Is.EqualTo(RoadPointId.Corner(RoadId, 1)));

            Undo.PerformUndo();
            Assert.That(Selected.IsEmpty);
            Input.Command("SoftDelete");
            Assert.That(Road.Corners, Has.Count.EqualTo(1));
        }

        [Test]
        public void ChangeFromOutside_DropsWhatIsGone()
        {
            Input.Click(OnSecond, EventModifiers.Shift);
            Component.Edit(editor => editor.RemoveRoad(SecondId));
            Input.Move(new Vector3(-20, 0, 30));

            Assert.That(Selected.IsEmpty);
        }

        [Test]
        public void Escape_ClearsTheSelectionFirst()
        {
            Input.Click(OnSecond, EventModifiers.Shift);
            Input.Key(KeyCode.Escape);

            Assert.That(Selected.IsEmpty);
            Assert.That(ToolManager.activeToolType, Is.EqualTo(typeof(RoadDrawingTool)));
        }

        [Test]
        public void EscapeWhileEnclosing_SelectsNothing()
        {
            PullBox(new Vector3(60, 0, -20), new Vector3(30, 0, 60));
            Input.Key(KeyCode.Escape);
            Input.Release(new Vector3(30, 0, 60), EventModifiers.Shift);

            Assert.That(Selected.IsEmpty);
            Assert.That(RoadDrawingTool.Active.Points, Is.Empty);
        }

        [Test]
        public void Drawing_ClearsTheSelection()
        {
            Input.Click(OnSecond, EventModifiers.Shift);
            Input.Click(new Vector3(-20, 0, 20));
            Assert.That(Selected.IsEmpty);

            Input.Click(new Vector3(-20, 0, 60));
            Input.Key(KeyCode.Return);
            Assert.That(Component.Network.Roads, Has.Count.EqualTo(3));
            Assert.That(Selected.IsEmpty);
        }

        private void PullBox(Vector3 from, Vector3 to)
        {
            Input.Press(Input.PositionOf(from), EventModifiers.Shift);
            Input.Pull(Input.PositionOf(to), EventModifiers.Shift);
        }
    }
}
