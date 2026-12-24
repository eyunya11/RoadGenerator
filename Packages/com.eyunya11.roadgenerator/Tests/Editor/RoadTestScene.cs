using System.Linq;
using RoadGenerator.Core;
using RoadGenerator.UnityRuntime;
using UnityEditor;
using UnityEngine;

namespace RoadGenerator.UnityEditorTools.Tests
{
    /// <summary>道路網のテストで共通に使う、作る操作と数える操作。</summary>
    internal static class RoadTestScene
    {
        public const string City = "city-two-lane";

        public static RoadMaterialSet Materials => AssetDatabase.LoadAssetAtPath<RoadMaterialSet>(
            "Packages/com.eyunya11.roadgenerator/Runtime/Unity/Standard/RoadMaterialSet.asset");

        public static int MeshCount => Resources.FindObjectsOfTypeAll<Mesh>().Count(mesh => mesh.name == "Road");

        public static RoadNetwork Network(string typeId, params Vec3[] points)
        {
            var network = new RoadNetwork();
            Add(network, typeId, points);
            return network;
        }

        public static void Add(RoadNetwork network, string typeId, params Vec3[] points) =>
            new RoadNetworkEditor(network, new RoadTypeLibrary(StandardRoadTypes.All)).AddRoad(typeId, points);

        public static RoadNetworkComponent Show(RoadNetwork network)
        {
            var component = new GameObject("Roads").AddComponent<RoadNetworkComponent>();
            component.Materials = Materials;
            component.Network = network;
            return component;
        }

        /// <summary>道路ごとの部品。</summary>
        public static Transform[] Roads(Component component) =>
            component.transform.Cast<Transform>().ToArray();

        public static LODGroup[] Chunks(Component component) => component.GetComponentsInChildren<LODGroup>(true);
    }
}
