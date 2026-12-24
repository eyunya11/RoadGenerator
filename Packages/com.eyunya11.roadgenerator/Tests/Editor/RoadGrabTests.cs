using System.Diagnostics;
using System.Linq;
using NUnit.Framework;
using RoadGenerator.Core;
using UnityEditor;
using UnityEditor.EditorTools;
using UnityEngine;

namespace RoadGenerator.UnityEditorTools.Tests
{
    public class RoadGrabTests : RoadEditingFixture
    {
        [Test]
        public void Corner_FollowsTheMouseAndCanBeUndone()
        {
            var to = new Vector3(63, 0, -7);
            Drag(Corner, to, EventModifiers.Shift);

            AssertNear(CornerAt(0), to);
            Assert.That(RoadDrawingTool.Active.Points, Is.Empty);
            Assert.That(RoadDrawingTool.Active.Selection.Points.Single(), Is.EqualTo(RoadPointId.Corner(RoadId, 0)));
            AssertNoPreview();

            Undo.PerformUndo();
            Assert.That(CornerAt(0), Is.EqualTo(Corner));
            Undo.PerformRedo();
            AssertNear(CornerAt(0), to);
        }

        [Test]
        public void WhileDragging_OnlyThePreviewChanges()
        {
            string before = JsonUtility.ToJson(Component.Network);
            Pull(Corner, new Vector3(63, 0, -7));

            Assert.That(JsonUtility.ToJson(Component.Network), Is.EqualTo(before));
            Assert.That(PreviewCount(), Is.EqualTo(1));

            Input.Release(new Vector3(63, 0, -7), EventModifiers.None);
            AssertNoPreview();
        }

        [Test]
        public void StraightPart_GetsACorner()
        {
            Use(RoadTestScene.Network(RoadTestScene.City, new Vec3(0, 0, 0), new Vec3(80, 0, 0)));
            Drag(new Vector3(30, 0, 0), new Vector3(30, 0, 15), EventModifiers.Shift);

            Assert.That(Road.Corners, Has.Count.EqualTo(1));
            AssertNear(CornerAt(0), new Vector3(30, 0, 15));
            Assert.That(RoadDrawingTool.Active.Selection.Points.Single(), Is.EqualTo(RoadPointId.Corner(RoadId, 0)));
        }

        [Test]
        public void Curve_ChangesItsRadius()
        {
            Vector3 middle = Middle();
            Drag(middle, Vector3.Lerp(middle, Corner, 0.6f), EventModifiers.None);

            Assert.That(Road.Corners[0].Mode, Is.EqualTo(CornerMode.Fixed));
            Assert.That(Road.Corners[0].Radius % 1, Is.Zero);
            Assert.That(CornerAt(0), Is.EqualTo(Corner));

            Drag(Middle(), middle + (middle - Corner), EventModifiers.None);
            Assert.That(Road.Corners[0].Mode, Is.EqualTo(CornerMode.Largest));
        }

        [Test]
        public void SharedEnd_TakesBothRoadsAlong()
        {
            RoadNetwork network = Bent();
            RoadTestScene.Add(network, "rural-two-lane", new Vec3(50, 0, 40), new Vec3(90, 0, 60));
            RoadTestScene.Add(network, "residential", new Vec3(50, 0, 40), new Vec3(10, 0, 60));
            Use(network);
            Assert.That(network.Nodes, Has.Count.EqualTo(4));
            int shared = Road.EndNodeId;

            Drag(End, new Vector3(56, 0, 47), EventModifiers.Shift);

            Assert.That(
                Component.Network.Roads.Count(road => road.StartNodeId == shared || road.EndNodeId == shared),
                Is.EqualTo(3));
            AssertNear(NodeAt(shared), new Vector3(56, 0, 47));
        }

        [Test]
        public void EndDroppedOnAnotherEnd_JoinsTheRoads()
        {
            RoadNetwork network = Bent();
            RoadTestScene.Add(network, RoadTestScene.City, new Vec3(80, 0, 60), new Vec3(80, 0, 10));
            Use(network);

            Drag(End, new Vector3(80, 0, 60), EventModifiers.None);
            Assert.That(Component.Network.Roads, Has.Count.EqualTo(1));
            Assert.That(RoadDrawingTool.Active.Selection.IsEmpty);

            Undo.PerformUndo();
            Assert.That(Component.Network.Roads, Has.Count.EqualTo(2));
            AssertNear(NodeAt(Road.EndNodeId), End);
        }

        [Test]
        public void TinyMove_StartsARoadInstead()
        {
            Vector2 from = Input.PositionOf(new Vector3(20, 0, 0));
            Input.Drag(from, from + new Vector2(0, 4), 0);

            Assert.That(RoadDrawingTool.Active.Points, Has.Count.EqualTo(1));
            Assert.That(Road.Corners, Has.Count.EqualTo(1));
        }

        [Test]
        public void Control_MovesSlowlyWithoutJumping()
        {
            Vector2 from = Input.PositionOf(Corner);
            Input.Press(from);
            Input.Pull(from + new Vector2(80, 0), EventModifiers.Control);
            float perPixel = 1 / (Input.PositionOf(new Vector3(1, 0, 0)) - Input.PositionOf(Vector3.zero)).magnitude;
            Assert.That(PreviewCorner().x - 50, Is.EqualTo(10 * perPixel).Within(0.05f));

            // Ctrlを離しただけでは動かない。Shiftで吸い付きを止めておく。
            Input.Pull(from + new Vector2(80, 0), EventModifiers.Shift);
            Assert.That(PreviewCorner().x - 50, Is.EqualTo(10 * perPixel).Within(0.05f));
            Input.Pull(from + new Vector2(90, 0), EventModifiers.Shift);
            Assert.That(PreviewCorner().x - 50, Is.EqualTo(20 * perPixel).Within(0.05f));
        }

        [Test]
        public void BackWhereItWas_RecordsNothing()
        {
            string first = JsonUtility.ToJson(Component.Network);
            Drag(End, new Vector3(50, 0, 55), EventModifiers.Shift);
            string before = JsonUtility.ToJson(Component.Network);
            Vector2 from = Input.PositionOf(Corner);
            Input.Press(from);
            Input.Pull(from + new Vector2(40, 0));
            Input.Pull(from);
            Input.Release(from);

            Assert.That(JsonUtility.ToJson(Component.Network), Is.EqualTo(before));
            Assert.That(RoadDrawingTool.Active.Points, Is.Empty);
            AssertNoPreview();

            Undo.PerformUndo();
            Assert.That(JsonUtility.ToJson(Component.Network), Is.EqualTo(first));
        }

        [TestCase("escape")]
        [TestCase("tool")]
        [TestCase("selection")]
        [TestCase("version")]
        [TestCase("destroy")]
        public void StoppingHalfway_PutsEverythingBack(string way)
        {
            int meshes = RoadTestScene.MeshCount;
            Pull(Corner, new Vector3(63, 0, -7));
            Assert.That(PreviewCount(), Is.EqualTo(1));
            switch (way)
            {
                case "escape":
                    Input.Key(KeyCode.Escape);
                    Assert.That(ToolManager.activeToolType, Is.EqualTo(typeof(RoadDrawingTool)));
                    break;
                case "tool":
                    Tools.current = Tool.Move;
                    break;
                case "selection":
                    Selection.activeObject = null;
                    break;
                case "version":
                    Component.Network.Version = RoadNetwork.CurrentVersion + 1;
                    break;
                case "destroy":
                    Object.DestroyImmediate(Component.gameObject);
                    break;
            }

            ActiveEditorTracker.sharedTracker.ForceRebuild();
            Input.Pull(Input.PositionOf(new Vector3(70, 0, -7)));
            Input.Release(new Vector3(70, 0, -7), EventModifiers.None);

            Assert.That(GUIUtility.hotControl, Is.Zero);
            if (Component == null)
            {
                Assert.That(RoadTestScene.MeshCount, Is.Zero);
                return;
            }

            Assert.That(RoadTestScene.MeshCount, Is.EqualTo(meshes));
            Assert.That(CornerAt(0), Is.EqualTo(Corner));
            AssertNoPreview();
            Assert.That(RoadDrawingTool.Active == null || RoadDrawingTool.Active.Points.Count == 0);
        }

        [Test]
        public void UndoHalfway_WaitsUntilTheMouseIsReleased()
        {
            Drag(Corner, new Vector3(60, 0, 5), EventModifiers.Shift);
            Vector3 moved = CornerAt(0);
            Assert.That((moved - Corner).magnitude, Is.GreaterThan(5));

            // マウスを押している間は、Unityが「元に戻す」を受け付けない。
            Pull(moved, new Vector3(70, 0, -7), EventModifiers.Shift);
            Undo.PerformUndo();
            Assert.That(CornerAt(0), Is.EqualTo(moved));
            Assert.That(PreviewCount(), Is.EqualTo(1));

            Input.Release(new Vector3(70, 0, -7), EventModifiers.Shift);
            AssertNear(CornerAt(0), new Vector3(70, 0, -7));
            AssertNoPreview();
            Undo.PerformUndo();
            Assert.That(CornerAt(0), Is.EqualTo(moved));
            Undo.PerformUndo();
            Assert.That(CornerAt(0), Is.EqualTo(Corner));
            Assert.That(RoadDrawingTool.Active != null);
        }

        [Test]
        public void ToolWithoutActivation_IgnoresInput()
        {
            RoadDrawingTool tool = ScriptableObject.CreateInstance<RoadDrawingTool>();
            Assert.DoesNotThrow(() => tool.OnToolGUI(null));
            Object.DestroyImmediate(tool);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void ElevatedCorner_KeepsItsHeight(bool hasGround)
        {
            if (hasGround)
            {
                var ground = new GameObject("Ground").AddComponent<BoxCollider>();
                ground.size = new Vector3(400, 2, 400);
                ground.transform.position = new Vector3(0, -1, 0);
            }

            Use(RoadTestScene.Network(
                RoadTestScene.City, new Vec3(0, 6, 0), new Vec3(50, 6, 0), new Vec3(50, 6, 40)));
            Input.Look(Quaternion.Euler(50, 0, 0));
            Drag(new Vector3(50, 6, 0), new Vector3(60, 6, 8), EventModifiers.Shift);

            Assert.That(CornerAt(0).y, Is.EqualTo(6).Within(1e-6f));
            AssertNear(CornerAt(0), new Vector3(60, 6, 8));
        }

        [Test]
        public void TooShort_IsRefused()
        {
            Use(RoadTestScene.Network(RoadTestScene.City, new Vec3(0, 0, 0), new Vec3(50, 0, 0)));
            string first = JsonUtility.ToJson(Component.Network);
            Drag(new Vector3(50, 0, 0), new Vector3(70, 0, 0), EventModifiers.Shift);
            string before = JsonUtility.ToJson(Component.Network);
            Drag(NodeAt(Road.EndNodeId), new Vector3(0, 0, 0), EventModifiers.Shift);

            Assert.That(JsonUtility.ToJson(Component.Network), Is.EqualTo(before));
            AssertNoPreview();

            Undo.PerformUndo();
            Assert.That(JsonUtility.ToJson(Component.Network), Is.EqualTo(first));
        }

        [Test]
        public void MovedNetwork_IsGrabbedUnderTheMouse()
        {
            Component.transform.SetPositionAndRotation(new Vector3(20, 10, 5), Quaternion.Euler(0, 30, 0));
            Vector3 from = Component.transform.TransformPoint(Corner);
            Vector3 to = from + new Vector3(9, 0, -6);
            Drag(from, to, EventModifiers.Shift);

            AssertNear(Component.transform.TransformPoint(CornerAt(0)), to);
        }

        [Test]
        public void LongRoadWithBranches_FollowsQuickly()
        {
            Vec3[] points = Enumerable.Range(0, 12).Select(i => new Vec3(i * 90, 0, i % 2 * 40)).ToArray();
            RoadNetwork network = RoadTestScene.Network(RoadTestScene.City, points);
            var editor = new RoadNetworkEditor(network, new RoadTypeLibrary(StandardRoadTypes.All));
            for (int i = 0; i < 5; i++)
            {
                var index = new RoadIndex(network, new RoadTypeLibrary(StandardRoadTypes.All));
                Vec3 on = index.Shape(network.Roads[0].Id).PointAt(100 + i * 180).Position;
                RoadDrawing.Commit(editor, new RoadDraft
                {
                    TypeId = RoadTestScene.City, Points = { on, on + new Vec3(20, 0, -80) },
                });
            }

            Use(network);
            Vector2 from = Input.PositionOf(new Vector3(90, 0, 40));
            Input.Press(from);
            Input.Pull(from + new Vector2(10, 0));
            var times = new double[15];
            for (int i = 0; i < times.Length; i++)
            {
                var watch = Stopwatch.StartNew();
                Input.Pull(from + new Vector2(11 + i, i));
                times[i] = watch.Elapsed.TotalMilliseconds;
            }

            Input.Key(KeyCode.Escape);
            double median = times.OrderBy(time => time).ElementAt(times.Length / 2);
            TestContext.WriteLine($"1 km、角10個、枝道5本をつかんで動かす: {median:F1} ms");
            Assert.That(median, Is.LessThan(50));
        }
    }
}
