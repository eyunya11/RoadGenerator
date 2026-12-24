using System.Collections;
using NUnit.Framework;
using RoadGenerator.Core;
using RoadGenerator.UnityRuntime;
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

            Component.enabled = false;
            yield return null;
            Assert.That(RoadTestScene.Roads(Component), Is.Empty);

            yield return new ExitPlayMode();
            Assert.That(RoadTestScene.Roads(Component), Has.Length.EqualTo(2));
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        }

        private static void MoveFirstRoad(RoadNetworkComponent component) =>
            component.Edit(editor => editor.MoveNode(component.Network.Roads[0].EndNodeId, new Vec3(80, 0, 10)));
    }
}
