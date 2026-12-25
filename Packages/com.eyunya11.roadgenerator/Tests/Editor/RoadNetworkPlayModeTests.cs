using System.Collections;
using System.Linq;
using NUnit.Framework;
using RoadGenerator.Core;
using RoadGenerator.UnityRuntime;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;

namespace RoadGenerator.UnityEditorTools.Tests
{
    // 再生を始めると、テストの変数は読み込み直しで消える。SetUp ももう一度呼ばれるので、使わない。
    public class RoadNetworkPlayModeTests
    {
        private static RoadNetworkComponent Component => Object.FindFirstObjectByType<RoadNetworkComponent>();

        [UnityTest]
        public IEnumerator PlayMode_ShowsAndEditsTheRoads()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RoadTestScene.Show(RoadTestScene.TwoRoads());
            yield return new EnterPlayMode();
            Assert.That(Application.isPlaying, Is.True);
            Assert.That(RoadTestScene.Roads(Component), Has.Length.EqualTo(2));

            Component.AddRoad(RoadTestScene.City, new[] { new Vector3(0, 0, 200), new Vector3(50, 0, 200) });
            MoveFirstRoad(Component);
            yield return null;
            Assert.That(RoadTestScene.Roads(Component), Has.Length.EqualTo(3));

            // 消した道路は、同じフレームでも当たらない。
            Component.Edit(editor => editor.RemoveRoad(Component.Network.Roads[1].Id));
            Physics.SyncTransforms();
            Assert.That(Physics.Raycast(new Vector3(40, 50, 100), Vector3.down), Is.False);

            Component.gameObject.SetActive(false);
            yield return null;
            Assert.That(RoadTestScene.MeshCount, Is.Zero);

            yield return new ExitPlayMode();
            Assert.That(RoadTestScene.Roads(Component), Has.Length.EqualTo(2));
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        }

        [UnityTest]
        public IEnumerator CrossingRoadInPlayMode_MakesAJunction()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RoadTestScene.Show(RoadTestScene.TwoRoads());
            yield return new EnterPlayMode();
            Component.AddRoad(RoadTestScene.City, new[] { new Vector3(20, 0, -50), new Vector3(20, 0, 50) });
            Component.AddRoad(RoadTestScene.City, new[] { new Vector3(60, 0, -50), new Vector3(60, 0, 50) });
            Assert.That(VisibleJunctions(), Is.EqualTo(2));
            Component.Edit(editor => editor.RemoveRoad(Component.Network.Roads[3].Id));
            Assert.That(VisibleJunctions(), Is.EqualTo(1));
            Physics.SyncTransforms();
            Assert.That(Physics.Raycast(new Vector3(20, 50, 0), Vector3.down), Is.True);

            yield return new ExitPlayMode();
            Assert.That(RoadTestScene.Junctions(Component), Is.Empty);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        }

        [UnityTest]
        public IEnumerator PausedPlayMode_ShowsOnlyTheLastPreview()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RoadTestScene.Show(RoadTestScene.TwoRoads());
            yield return new EnterPlayMode();
            EditorApplication.isPaused = true;
            for (int i = 0; i < 30; i++)
            {
                PreviewFirstRoad(Component, 90 + i);
                Assert.That(VisibleRoads(), Is.EqualTo(2));
                yield return null;
            }

            Component.EndPreview();
            Assert.That(VisibleRoads(), Is.EqualTo(2));
            MoveFirstRoad(Component);
            Assert.That(VisibleRoads(), Is.EqualTo(2));

            EditorApplication.isPaused = false;
            yield return new ExitPlayMode();
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        }

        private static int VisibleRoads() =>
            RoadTestScene.Roads(Component).Count(road => road.gameObject.activeSelf);

        private static int VisibleJunctions() =>
            RoadTestScene.Junctions(Component).Count(junction => junction.gameObject.activeSelf);

        private static void PreviewFirstRoad(RoadNetworkComponent component, double x)
        {
            RoadNetwork edited = component.Network.Clone();
            var editor = new RoadNetworkEditor(edited, component.TypeSource);
            editor.MoveNode(edited.Roads[0].EndNodeId, new Vec3(x, 0, 0));
            component.ShowPreview(edited, editor.ChangedRoadIds);
        }

        private static void MoveFirstRoad(RoadNetworkComponent component) =>
            component.Edit(editor => editor.MoveNode(component.Network.Roads[0].EndNodeId, new Vec3(80, 0, 10)));
    }
}
