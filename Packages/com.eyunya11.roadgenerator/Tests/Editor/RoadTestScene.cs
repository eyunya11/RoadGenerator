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

        /// <summary>離れた、長さ80 mの2本。</summary>
        public static RoadNetwork TwoRoads()
        {
            RoadNetwork network = Network(City, new Vec3(0, 0, 0), new Vec3(80, 0, 0));
            Add(network, City, new Vec3(0, 0, 100), new Vec3(80, 0, 100));
            return network;
        }

        public static RoadNetworkComponent Show(RoadNetwork network)
        {
            var component = new GameObject("Roads").AddComponent<RoadNetworkComponent>();
            component.Materials = Materials;
            component.Network = network;
            return component;
        }

        /// <summary>道路ごとの部品。</summary>
        public static Transform[] Roads(Component component) => Parts(component, "道路");

        /// <summary>交差点ごとの部品。</summary>
        public static Transform[] Junctions(Component component) => Parts(component, "交差点");

        /// <summary>番号で選んだ道路の部品。仮の表示は選ばない。</summary>
        public static Transform Road(Component component, int id) =>
            Roads(component).Single(road => road.name == $"道路 {id}");

        /// <summary>道路の部品の、いちばん細かい形の大きさ。長さ100 mまでの道路で使う。</summary>
        public static Vector3 Size(RoadNetworkComponent component, int index) =>
            Road(component, component.Network.Roads[index].Id)
                .GetComponentInChildren<MeshFilter>(true).sharedMesh.bounds.size;

        public static LODGroup[] Chunks(Component component) => component.GetComponentsInChildren<LODGroup>(true);

        private static Transform[] Parts(Component component, string name) => component.transform.Cast<Transform>()
            .Where(part => part.name.StartsWith(name) || part.name.StartsWith("仮の" + name)).ToArray();
    }
}
