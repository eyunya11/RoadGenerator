using System.Linq;
using NUnit.Framework;
using RoadGenerator.Core;
using RoadGenerator.UnityRuntime;
using UnityEditor;
using UnityEditor.EditorTools;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UIElements;

namespace RoadGenerator.UnityEditorTools.Tests
{
    /// <summary>引いた道路を直すテストの、共通の準備と操作。直角に曲がる道路が1本ある。</summary>
    public abstract class RoadEditingFixture
    {
        protected static readonly Vector3 Corner = new Vector3(50, 0, 0);
        protected static readonly Vector3 End = new Vector3(50, 0, 40);

        protected SceneInput Input { get; private set; }

        protected RoadNetworkComponent Component { get; private set; }

        [SetUp]
        public void SetUp()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RoadDrawingSettings.instance.Reset();
            Undo.ClearAll();
            Input = new SceneInput();
            Use(Bent());
        }

        [TearDown]
        public void TearDown()
        {
            ToolManager.RestorePreviousPersistentTool();
            Selection.activeObject = null;
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RoadDrawingSettings.instance.Reset();
        }

        protected Road Road => Component.Network.Roads[0];

        protected int RoadId => Road.Id;

        protected static RoadNetwork Bent() => RoadTestScene.Network(
            RoadTestScene.City, new Vec3(0, 0, 0), new Vec3(50, 0, 0), new Vec3(50, 0, 40));

        protected void Use(RoadNetwork network)
        {
            if (Component != null)
            {
                ToolManager.RestorePreviousPersistentTool();
                Object.DestroyImmediate(Component.gameObject);
            }

            Component = RoadTestScene.Show(network);
            Selection.activeGameObject = Component.gameObject;
            ActiveEditorTracker.sharedTracker.ForceRebuild();
            ToolManager.SetActiveTool<RoadDrawingTool>();
            Assert.That(ToolManager.activeToolType, Is.EqualTo(typeof(RoadDrawingTool)));
        }

        protected void Pull(Vector3 from, Vector3 to, EventModifiers modifiers = EventModifiers.None)
        {
            Vector2 start = Input.PositionOf(from);
            Vector2 end = Input.PositionOf(to);
            Input.Press(start);
            Input.Pull((start + end) / 2, modifiers);
            Input.Pull(end, modifiers);
        }

        protected void Drag(Vector3 from, Vector3 to, EventModifiers modifiers)
        {
            Pull(from, to, modifiers);
            Input.Release(to, modifiers);
        }

        /// <summary>画面に並び終わっていないボタンも押せる。</summary>
        protected static void Click(Button button)
        {
            using (var submit = NavigationSubmitEvent.GetPooled())
            {
                submit.target = button;
                button.SendEvent(submit);
            }
        }

        protected int PreviewCount() =>
            RoadTestScene.Roads(Component).Count(road => road.name.StartsWith("仮の道路"));

        protected Vector3 PreviewCorner() =>
            RoadDrawingTool.Active.DragPreview.Network.Roads[0].Corners[0].Position.ToVector3();

        protected void AssertNoPreview()
        {
            Assert.That(PreviewCount(), Is.Zero);
            Assert.That(RoadTestScene.Roads(Component).All(road => road.gameObject.activeSelf));
        }

        protected Vector3 Middle()
        {
            PlanCurve plan = Component.Index.Shape(RoadId).Plan;
            return new Vec3(plan.PointAt(plan.Corners[0].MiddleDistance).Position, 0).ToVector3();
        }

        protected Vector3 CornerAt(int index) => Road.Corners[index].Position.ToVector3();

        protected Vector3 NodeAt(int id) => Component.Network.FindNode(id).Position.ToVector3();

        /// <summary>画面の1画素より細かくは狙えないので、その分だけずれてもよい。</summary>
        protected static void AssertNear(Vector3 actual, Vector3 expected) =>
            Assert.That((actual - expected).magnitude, Is.LessThan(0.2f), $"{actual} と {expected}");
    }
}
