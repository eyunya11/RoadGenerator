using System.Linq;
using RoadGenerator.Core;
using RoadGenerator.UnityEditorTools;
using RoadGenerator.UnityRuntime;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RoadGenerator.DevTools
{
    /// <summary>5種類の道路と並木道を並べた、見た目を確かめるためのシーンを作る。</summary>
    public static class SampleSceneBuilder
    {
        public const string ScenePath = "Assets/Scenes/RoadTypes.unity";

        private static readonly float[] Positions = { 0, 40, 75, 100, 125, 150 };
        private const float TreeLinedPosition = 190;

        public static void Build()
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
            var component = RoadNetworkMenu.Create(null).GetComponent<RoadNetworkComponent>();
            string[] types = StandardRoadTypes.All.Select(type => type.Id).Append("residential").ToArray();
            for (int i = 0; i < types.Length; i++)
            {
                AddRoad(types[i], Positions[i]);
            }

            Road city = component.Network.Roads[1];
            city.Ranges.Add(new RoadRange { Start = 40, End = 60, Side = RoadSide.Left, Kind = RangeKind.NoKerb });
            city.Ranges.Add(new RoadRange
            {
                Start = 60, End = 110, Kind = RangeKind.CenterLine, Style = LineStyle.Solid, Color = LineColor.Orange,
            });
            component.Network.Roads[5].TypeId = "missing-sample";

            int treeLined = AddRoad("city-avenue", TreeLinedPosition);
            foreach (RoadObjectKind kind in new[] { RoadObjectKind.StreetTree, RoadObjectKind.StreetLight })
            {
                component.Edit(editor => editor.AddRange(
                    treeLined, new RoadRange { End = 1000, Kind = RangeKind.Objects, Object = kind, IsOn = true }));
            }

            component.RebuildAll();

            GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "地面";
            ground.transform.position = new Vector3(100, -0.3f, 180);
            ground.transform.localScale = new Vector3(100, 1, 100);
            ground.GetComponent<Renderer>().sharedMaterial = component.Materials.For(SurfaceKind.Median);

            Camera camera = Camera.main;
            camera.transform.position = new Vector3(60, 60, -70);
            camera.transform.LookAt(new Vector3(95, 0, 110));
            camera.farClipPlane = 3000;
            EditorSceneManager.SaveScene(scene, ScenePath);

            int AddRoad(string type, float x) => component.AddRoad(type, new[]
            {
                new Vector3(x, 0, 0), new Vector3(x, 0, 120), new Vector3(x + 60, 0, 220), new Vector3(x + 60, 6, 360),
            }).RoadId;
        }
    }
}
