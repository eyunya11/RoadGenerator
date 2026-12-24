using System;
using System.Linq;
using NUnit.Framework;
using RoadGenerator.Core;
using RoadGenerator.UnityRuntime;
using UnityEditor;
using UnityEditor.EditorTools;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace RoadGenerator.UnityEditorTools.Tests
{
    public class RoadDrawingToolTests
    {
        private const string ScenePath = "Assets/RoadDrawingToolTests.unity";

        private const string PrefabPath = "Assets/RoadDrawingToolTests.prefab";

        /// <summary>街の2車線を、平らな地面に埋まらないように上げる高さ。</summary>
        private const float CityLift = 0.12f;

        private SceneInput _input;
        private RoadNetworkComponent _component;

        [SetUp]
        public void SetUp()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RoadDrawingSettings.instance.Reset();
            Undo.ClearAll();
            _input = new SceneInput();
            Use(new RoadNetwork());
        }

        [TearDown]
        public void TearDown()
        {
            ToolManager.RestorePreviousPersistentTool();
            Selection.activeObject = null;
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            AssetDatabase.DeleteAsset(ScenePath);
            AssetDatabase.DeleteAsset(PrefabPath);
            RoadDrawingSettings.instance.Reset();
        }

        [Test]
        public void RightClick_FinishesTheRoad()
        {
            DrawCorner();
            Assert.That(Points, Is.EqualTo(3));
            _input.RightClick(new Vector3(70, 0, 60));

            Road road = _component.Network.Roads.Single();
            Assert.That(road.Corners, Has.Count.EqualTo(1));
            AssertNear(NodeAt(road.StartNodeId), new Vector3(0, 0, 0));
            AssertNear(road.Corners[0].Position.ToVector3(), new Vector3(50, 0, 0));
            AssertNear(NodeAt(road.EndNodeId), new Vector3(50, 0, 40));
            Assert.That(Points, Is.Zero);
            AssertNoPreview();
        }

        [TestCase("Return")]
        [TestCase("KeypadEnter")]
        [TestCase("doubleClick")]
        [TestCase("lastPoint")]
        public void OtherWays_FinishTheRoad(string way)
        {
            DrawCorner();
            switch (way)
            {
                case "doubleClick":
                    _input.Click(new Vector3(50, 0, 40), count: 2);
                    break;
                case "lastPoint":
                    _input.Click(new Vector3(50.2f, 0, 40));
                    break;
                default:
                    _input.Key((KeyCode)Enum.Parse(typeof(KeyCode), way));
                    break;
            }

            Assert.That(_component.Network.Roads.Single().Corners, Has.Count.EqualTo(1));
            AssertNear(NodeAt(_component.Network.Roads[0].EndNodeId), new Vector3(50, 0, 40));
            Assert.That(Points, Is.Zero);
        }

        [Test]
        public void Undo_GoesBackOnePointAtATime()
        {
            DrawCorner();
            Undo.PerformUndo();
            Assert.That(Points, Is.EqualTo(2));
            Assert.That(_component.Network.Roads, Is.Empty);

            Undo.PerformRedo();
            Assert.That(Points, Is.EqualTo(3));

            Undo.PerformUndo();
            Undo.PerformUndo();
            Undo.PerformUndo();
            Assert.That(Points, Is.Zero);
            Assert.That(_component != null);
            AssertNoPreview();
        }

        [Test]
        public void Undo_RemovesAFinishedRoadAtOnce()
        {
            DrawCorner();
            _input.Key(KeyCode.Return);
            Undo.PerformUndo();
            Assert.That(_component.Network.Roads, Is.Empty);
            Assert.That(Points, Is.Zero);

            Undo.PerformRedo();
            Assert.That(_component.Network.Roads, Has.Count.EqualTo(1));
        }

        [Test]
        public void Escape_KeepsOtherOperations()
        {
            Transform other = new GameObject("Other").transform;
            _input.Click(new Vector3(0, 0, 0));
            _input.Click(new Vector3(50, 0, 0));
            Undo.IncrementCurrentGroup();
            Undo.RecordObject(other, "動かす");
            other.position = Vector3.one;
            Undo.FlushUndoRecordObjects();
            _input.Key(KeyCode.Escape);

            Assert.That(Points, Is.Zero);
            Assert.That(_component.Network.Roads, Is.Empty);
            Assert.That(other.position, Is.EqualTo(Vector3.one));
            AssertNoPreview();
            Undo.PerformUndo();
            Assert.That(other.position, Is.EqualTo(Vector3.zero));
            Assert.That(Points, Is.Zero);

            // 点の記録が残っていると、ここで1つ前の点が戻ってしまう。
            Undo.PerformUndo();
            Assert.That(Points, Is.Zero);
        }

        [Test]
        public void OnePoint_MakesNoRoad()
        {
            _input.Click(new Vector3(0, 0, 0));
            _input.RightClick(new Vector3(40, 0, 0));
            Assert.That(_component.Network.Roads, Is.Empty);
            Assert.That(Points, Is.Zero);

            Undo.PerformUndo();
            Assert.That(Points, Is.Zero);
        }

        [Test]
        public void RightDrag_KeepsDrawing()
        {
            DrawCorner();
            Vector2 start = _input.PositionOf(new Vector3(30, 0, 30));
            _input.Drag(start, start + new Vector2(40, 0), 1);

            Assert.That(Points, Is.EqualTo(3));
            Assert.That(_component.Network.Roads, Is.Empty);
        }

        [Test]
        public void Dragging_PlacesBothEnds()
        {
            _input.Drag(
                _input.PositionOf(new Vector3(0, 0, 0)), _input.PositionOf(new Vector3(60, 0, 0)), 0);
            Assert.That(Points, Is.EqualTo(2));

            _input.Key(KeyCode.Return);
            Assert.That(Length(), Is.EqualTo(60).Within(0.5));
        }

        [TestCase(EventModifiers.None, 1)]
        [TestCase(EventModifiers.Shift, 2)]
        public void Shift_StopsSnapping(EventModifiers modifiers, int roads)
        {
            _component.AddRoad(RoadTestScene.City, new[] { new Vector3(0, 0, 0), new Vector3(50, 0, 0) });
            _input.Click(new Vector3(50.5f, 0, 0.3f), modifiers);
            _input.Click(new Vector3(80, 0, 0));
            _input.Key(KeyCode.Return);

            // 端に吸い付けば、同じ種類の道路なので1本にまとまる。
            Assert.That(_component.Network.Roads, Has.Count.EqualTo(roads));
        }

        [Test]
        public void PageKeys_ChangeTheHeight()
        {
            _input.Key(KeyCode.PageUp);
            _input.Key(KeyCode.PageUp);
            _input.Click(new Vector3(0, 0, 0));
            _input.Key(KeyCode.PageDown, EventModifiers.Shift);
            _input.Click(new Vector3(60, 0, 0));
            _input.Key(KeyCode.Return);

            Road road = _component.Network.Roads.Single();
            Assert.That(NodeAt(road.StartNodeId).y, Is.EqualTo(2 + CityLift).Within(1e-4f));
            Assert.That(NodeAt(road.EndNodeId).y, Is.EqualTo(-3 + CityLift).Within(1e-4f));
            Assert.That(RoadDrawingSettings.instance.HeightOffset, Is.EqualTo(-3));
        }

        [TestCase("SoftDelete")]
        [TestCase("Delete")]
        [TestCase("Cut")]
        public void DeleteCommands_KeepTheNetwork(string command)
        {
            _input.Command(command);
            Assert.That(_component != null);
        }

        [TestCase("selection")]
        [TestCase("tool")]
        [TestCase("destroy")]
        [TestCase("scene")]
        public void LeavingTheTool_ThrowsTheDraftAway(string way)
        {
            int meshes = RoadTestScene.MeshCount;
            DrawCorner();
            Assert.That(RoadTestScene.Roads(_component), Is.Not.Empty);
            switch (way)
            {
                case "selection":
                    Selection.activeObject = null;
                    break;
                case "tool":
                    Tools.current = Tool.Move;
                    break;
                case "destroy":
                    Object.DestroyImmediate(_component.gameObject);
                    break;
                case "scene":
                    EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                    break;
            }

            // 道具の切り替えは、次に画面が動いたときに反映される。
            ActiveEditorTracker.sharedTracker.ForceRebuild();
            _input.Move(new Vector3(10, 0, 10));

            Assert.That(ToolManager.activeToolType, Is.Not.EqualTo(typeof(RoadDrawingTool)));
            Assert.That(RoadTestScene.MeshCount, Is.EqualTo(meshes));
            if (_component != null)
            {
                Assert.That(_component.Network.Roads, Is.Empty);
                AssertNoPreview();
            }
        }

        [Test]
        public void MovedNetwork_IsDrawnUnderTheMouse()
        {
            _component.transform.SetPositionAndRotation(new Vector3(20, 10, 5), Quaternion.Euler(0, 30, 0));
            var start = new Vector3(10, 10, 10);
            var end = new Vector3(55, 10, 32);
            _input.Click(start, EventModifiers.Shift);
            _input.Click(end, EventModifiers.Shift);
            _input.Key(KeyCode.Return);

            Road road = _component.Network.Roads.Single();
            AssertNear(_component.transform.TransformPoint(NodeAt(road.StartNodeId)), start);
            AssertNear(_component.transform.TransformPoint(NodeAt(road.EndNodeId)), end);
        }

        [Test]
        public void Ground_GivesTheHeight()
        {
            var ground = new GameObject("Ground").AddComponent<BoxCollider>();
            ground.size = new Vector3(400, 2, 400);
            ground.transform.position = new Vector3(0, 2, 0);
            _component.AddRoad(RoadTestScene.City, new[] { new Vector3(0, 8, 0), new Vector3(80, 8, 0) });

            // 1つ目は道路の外、2つ目は高架の道路の真上。
            _input.Click(new Vector3(30, 3, 30), EventModifiers.Shift);
            _input.Click(new Vector3(30, 3, 0), EventModifiers.Shift);
            _input.Key(KeyCode.Return);

            Road road = _component.Network.Roads.Last();
            Assert.That(NodeAt(road.StartNodeId).y, Is.EqualTo(3 + CityLift).Within(0.01f));
            Assert.That(NodeAt(road.EndNodeId).y, Is.EqualTo(3 + CityLift).Within(0.01f));
        }

        [Test]
        public void LookingAtTheSky_PlacesNothing()
        {
            _input.Look(Quaternion.Euler(-60, 0, 0), 500);
            var middle = new Vector2(400, 300);
            _input.Drag(middle, middle, 0);
            Assert.That(Points, Is.Zero);
        }

        [Test]
        public void Preview_FollowsTheMouseWithoutChangingTheScene()
        {
            EditorSceneManager.SaveScene(_component.gameObject.scene, ScenePath);
            _input.Click(new Vector3(0, 0, 0));
            _input.Move(new Vector3(60, 0, 0));

            var bounds = new Bounds();
            foreach (MeshRenderer renderer in _component.GetComponentsInChildren<MeshRenderer>())
            {
                bounds.Encapsulate(renderer.bounds);
            }

            Assert.That(bounds.max.x, Is.EqualTo(60).Within(0.5f));
            Assert.That(_component.Network.Roads, Is.Empty);
            Assert.That(_component.gameObject.scene.isDirty, Is.False);
        }

        [Test]
        public void Guides_AreDrawnWithoutErrors()
        {
            _component.AddRoad(RoadTestScene.City, new[] { new Vector3(0, 0, 60), new Vector3(80, 0, 60) });
            RoadDrawingSettings.instance.HeightOffset = 3;
            int drawn = 0;
            SceneView.duringSceneGui += Count;
            _input.Move(new Vector3(20, 0, 20));
            _input.Repaint();
            _input.Click(new Vector3(0, 0, 0));
            _input.Click(new Vector3(20, 0, 0));
            _input.Move(new Vector3(40, 0, 0.2f));
            Assert.That(RoadDrawingTool.Active.Snap.Second, Is.EqualTo(SnapKind.SameLength));
            Assert.That(RoadDrawingTool.Active.Preview.Warnings, Is.Empty);
            _input.Repaint();
            _input.Move(new Vector3(20, 0, 6));
            Assert.That(RoadDrawingTool.Active.Preview.Warnings, Is.Not.Empty);
            _input.Repaint();

            SceneView.duringSceneGui -= Count;
            Assert.That(drawn, Is.GreaterThanOrEqualTo(3));
            LogAssert.NoUnexpectedReceived();

            void Count(SceneView view) => drawn += Event.current.type == EventType.Repaint ? 1 : 0;
        }

        [Test]
        public void Parallel_MakesTwoRoadsInOneStep()
        {
            RoadDrawingSettings.instance.IsParallel = true;
            _input.Click(new Vector3(0, 0, 0));
            _input.Click(new Vector3(60, 0, 0));
            _input.Key(KeyCode.Return);
            Assert.That(_component.Network.Roads, Has.Count.EqualTo(2));

            // 街の2車線の幅11 mに、2 mを足す。
            Assert.That(NodeAt(_component.Network.Roads[1].StartNodeId).z, Is.EqualTo(-13).Within(0.01f));
            Undo.PerformUndo();
            Assert.That(_component.Network.Roads, Is.Empty);
        }

        [TestCase("city-avenue")]
        [TestCase("city-two-lane")]
        [TestCase("residential")]
        [TestCase("rural-two-lane")]
        [TestCase("rural-narrow")]
        public void RoadOnFlatGround_IsNotBuried(string typeId)
        {
            RoadDrawingSettings.instance.TypeId = typeId;
            DrawCorner();
            _input.Key(KeyCode.Return);

            // 上を向いた面は、どれも地面（高さ0）より上に出る。横の面の下は、地面に届いてすき間を隠す。
            MeshFilter[] parts = _component.GetComponentsInChildren<MeshFilter>();
            float lowestTop = parts.SelectMany(part => part.sharedMesh.vertices
                .Zip(part.sharedMesh.normals, (vertex, normal) => (Vertex: vertex, Normal: normal))
                .Where(at => at.Normal.y > 0.5f).Select(at => part.transform.TransformPoint(at.Vertex).y)).Min();
            float lowest = parts.SelectMany(part => part.sharedMesh.vertices.Select(part.transform.TransformPoint))
                .Min(at => at.y);
            Assert.That(lowestTop, Is.InRange(0.03f, 0.1f));
            Assert.That(lowest, Is.LessThan(-0.1f));
        }

        [Test]
        public void SwitchedOffSnap_IsNotUsed()
        {
            Use(RoadTestScene.TwoRoads());
            Vec3 end = _component.Network.FindNode(_component.Network.Roads[0].EndNodeId).Position;
            _input.Move(end.ToVector3());
            Assert.That(RoadDrawingTool.Active.Snap.Kind, Is.EqualTo(SnapKind.RoadEnd));

            RoadDrawingSettings.instance.SetSnaps(new[] { SnapKind.RoadEnd, SnapKind.RoadMiddle }, false);
            _input.Move(end.ToVector3());
            Assert.That(RoadDrawingTool.Active.Snap.Kind, Is.Not.EqualTo(SnapKind.RoadEnd));
            Assert.That(RoadDrawingTool.Active.Snap.RoadId, Is.Zero);
        }

        [Test]
        public void NewerData_CannotBeDrawnOn()
        {
            ToolManager.RestorePreviousPersistentTool();
            _component.Network = new RoadNetwork { Version = RoadNetwork.CurrentVersion + 1 };
            ActiveEditorTracker.sharedTracker.ForceRebuild();
            try
            {
                ToolManager.SetActiveTool<RoadDrawingTool>();
            }
            catch (InvalidOperationException)
            {
                // 使えない道具は、Unityが断ることがある。
            }

            Assert.That(RoadDrawingTool.Active, Is.Null);
        }

        [Test]
        public void AltBeforeTheRelease_StillPlacesThePoint()
        {
            _input.Press(new Vector3(20, 0, 0));
            Assert.That(GUIUtility.hotControl, Is.Not.Zero);
            _input.Release(new Vector3(20, 0, 0), EventModifiers.Alt);

            Assert.That(GUIUtility.hotControl, Is.Zero);
            Assert.That(Points, Is.EqualTo(1));
        }

        [Test]
        public void LeavingWhilePressing_ReleasesTheMouse()
        {
            _input.Press(new Vector3(20, 0, 0));
            Tools.current = Tool.Move;

            Assert.That(GUIUtility.hotControl, Is.Zero);
        }

        [Test]
        public void NoTypes_KeepsThePoints()
        {
            _component.Types = ScriptableObject.CreateInstance<RoadTypeCatalog>();
            DrawCorner();
            _input.Key(KeyCode.Return);

            Assert.That(Points, Is.EqualTo(3));
            Assert.That(_component.Network.Roads, Is.Empty);
        }

        [Test]
        public void PrefabAsset_CannotBeDrawnOn()
        {
            ToolManager.RestorePreviousPersistentTool();
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(_component.gameObject, PrefabPath);
            Button Find(RoadNetworkComponent component) => Editor.CreateEditor(component).CreateInspectorGUI()
                .Query<Button>().Where(button => button.text == "道路を引く").First();

            Assert.That(Find(_component).enabledSelf, Is.True);
            Assert.That(Find(prefab.GetComponent<RoadNetworkComponent>()).enabledSelf, Is.False);
        }

        private int Points => RoadDrawingTool.Active == null ? 0 : RoadDrawingTool.Active.Points.Count;

        private void Use(RoadNetwork network)
        {
            _component = RoadTestScene.Show(network);
            Selection.activeGameObject = _component.gameObject;
            ActiveEditorTracker.sharedTracker.ForceRebuild();
            ToolManager.SetActiveTool<RoadDrawingTool>();
            Assert.That(ToolManager.activeToolType, Is.EqualTo(typeof(RoadDrawingTool)));
        }

        private void DrawCorner()
        {
            _input.Click(new Vector3(0, 0, 0));
            _input.Click(new Vector3(50, 0, 0));
            _input.Click(new Vector3(50, 0, 40));
        }

        private void AssertNoPreview() => Assert.That(
            RoadTestScene.Roads(_component), Has.Length.EqualTo(_component.Network.Roads.Count));

        private Vector3 NodeAt(int id) => _component.Network.FindNode(id).Position.ToVector3();

        private double Length() => _component.Index.Shape(_component.Network.Roads[0].Id).Length;

        /// <summary>画面の1画素より細かくは狙えないので、その分だけずれてもよい。</summary>
        private static void AssertNear(Vector3 actual, Vector3 expected) =>
            Assert.That((actual - expected).magnitude, Is.LessThan(0.2f), $"{actual} と {expected}");
    }
}
