using System;
using System.Linq;
using RoadGenerator.Core;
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

        /// <summary>付属の種類、材質、置く物のモデルが入った、空の道路網を置く。</summary>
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
            FillObjects(component);
            Undo.RegisterCreatedObjectUndo(created, "道路網を置く");
            Selection.activeGameObject = created;
            return created;
        }

        /// <summary>
        /// 置く物のモデルの組が空なら、付属の組を入れる。組がない頃に作った道路網でも、置くとすぐ見えるようにする。
        /// 先に <c>Undo.RecordObject</c> を呼んでおく。
        /// </summary>
        public static void FillObjects(RoadNetworkComponent component)
        {
            if (component.Objects == null)
            {
                component.Objects = AssetDatabase.LoadAssetAtPath<RoadObjectSet>(Standard + "RoadObjectSet.asset");
            }
        }

        /// <summary>街路樹、標識、信号などを置くことになっているのに、モデルの組が空で出ないか。</summary>
        /// <param name="network">調べる中身。編集する前の写しでもよい。</param>
        internal static bool LacksObjects(RoadNetworkComponent component, RoadNetwork network) =>
            component.Objects == null && (network.Roads.Any(road =>
                road.Ranges.Any(range => range.Kind == RangeKind.Objects && range.IsOn)
                || (component.TypeSource.Find(road.TypeId) is RoadType type
                    && ((RoadObjectKind[])Enum.GetValues(typeof(RoadObjectKind))).Any(kind => type.RowFor(kind).IsOn)))
                || network.Crosswalks.Any(crosswalk => crosswalk.HasButton)
                || HasJunctionObjects(
                    network == component.Network ? component.Index : new RoadIndex(network, component.TypeSource)));

        private static bool HasJunctionObjects(RoadIndex index) => index.Network.Roads
            .SelectMany(road => index.JunctionsOf(road.Id)).Any(junction => junction.Control == JunctionControl.Signal
                || junction.Mouths.Any(mouth => mouth.Layout.Equipment.HasStopSign));

        [MenuItem("GameObject/Road Generator/道路網", false, 10)]
        private static void CreateFromMenu(MenuCommand command) => Create(command.context as GameObject);
    }
}
