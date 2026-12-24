using System.Linq;
using RoadGenerator.UnityRuntime;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RoadGenerator.UnityEditorTools
{
    /// <summary>
    /// 新しい版で作られた道路網があるシーンを、保存させない。
    /// 保存すると、この版が知らないデータが消えてしまうため。
    /// </summary>
    internal sealed class NewerVersionSaveGuard : AssetModificationProcessor
    {
        private static string[] OnWillSaveAssets(string[] paths)
        {
            Scene[] scenes = Enumerable.Range(0, SceneManager.sceneCount).Select(SceneManager.GetSceneAt).ToArray();
            string[] newer = scenes.Where(HasNewerNetwork).Select(scene => scene.path).ToArray();
            if (newer.Length == 0)
            {
                return paths;
            }

            // 開いているシーンのものではない行き先は、名前を付けた保存かもしれない。どのシーンかは分からないので止める。
            string[] blocked = paths
                .Where(path => newer.Contains(path)
                    || (path.EndsWith(".unity") && scenes.All(scene => scene.path != path)))
                .ToArray();
            foreach (string path in blocked)
            {
                Debug.LogError(
                    $"新しい版のRoad Generatorで作られた道路網が開かれているため、{path} を保存しませんでした。"
                    + "Road Generatorを更新してください。");
            }

            return paths.Except(blocked).ToArray();
        }

        private static bool HasNewerNetwork(Scene scene) =>
            scene.isLoaded && scene.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<RoadNetworkComponent>(true))
                .Any(component => !component.CanEdit);
    }
}
