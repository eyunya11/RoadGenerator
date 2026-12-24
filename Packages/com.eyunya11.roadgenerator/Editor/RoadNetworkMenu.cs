using RoadGenerator.UnityRuntime;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace RoadGenerator.UnityEditorTools
{
    /// <summary>道路網をシーンに置くメニュー。</summary>
    public static class RoadNetworkMenu
    {
        internal const string Standard = "Packages/com.eyunya11.roadgenerator/Runtime/Unity/Standard/";

        /// <summary>付属の種類と材質が入った、空の道路網を置く。</summary>
        /// <param name="parent">入れる先。null なら、開いているシーンかプレハブのいちばん上に置く。</param>
        public static GameObject Create(GameObject parent)
        {
            var created = new GameObject("道路網");
            if (parent == null)
            {
                StageUtility.PlaceGameObjectInCurrentStage(created);
            }

            GameObjectUtility.SetParentAndAlign(created, parent);
            var component = created.AddComponent<RoadNetworkComponent>();
            component.Types = AssetDatabase.LoadAssetAtPath<RoadTypeCatalog>(Standard + "RoadTypeCatalog.asset");
            component.Materials = AssetDatabase.LoadAssetAtPath<RoadMaterialSet>(Standard + "RoadMaterialSet.asset");
            Undo.RegisterCreatedObjectUndo(created, "道路網を置く");
            Selection.activeGameObject = created;
            return created;
        }

        [MenuItem("GameObject/Road Generator/道路網", false, 10)]
        private static void CreateFromMenu(MenuCommand command) => Create(command.context as GameObject);
    }
}
