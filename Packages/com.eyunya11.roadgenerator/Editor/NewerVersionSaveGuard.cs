using System.Collections.Generic;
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
            string[] blocked = paths.Intersect(NewerScenePaths()).ToArray();
            foreach (string path in blocked)
            {
                Debug.LogError(
                    $"{path} には、新しい版のRoad Generatorで作られた道路網があるため、保存しませんでした。"
                    + "Road Generatorを更新してください。");
            }

            return paths.Except(blocked).ToArray();
        }

        private static IEnumerable<string> NewerScenePaths()
        {
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                Scene scene = SceneManager.GetSceneAt(i);
                if (scene.isLoaded && scene.GetRootGameObjects()
                    .SelectMany(root => root.GetComponentsInChildren<RoadNetworkComponent>(true))
                    .Any(component => !component.CanEdit))
                {
                    yield return scene.path;
                }
            }
        }
    }
}
