using System.Linq;
using RoadGenerator.Core;
using RoadGenerator.UnityEditorTools;
using RoadGenerator.UnityRuntime;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace RoadGenerator.DevTools
{
    /// <summary>5種類の道路、並木道、交差点を並べた、見た目を確かめるためのシーンを作る。</summary>
    public static class SampleSceneBuilder
    {
        public const string ScenePath = "Assets/Scenes/RoadTypes.unity";

        private static readonly float[] Positions = { 0, 40, 75, 100, 125, 150 };
        private const float TreeLinedPosition = 190;

        private const float JunctionLine = -150;
        private const float JunctionSpacing = 80;
        private const int JunctionsInLine = 7;

        /// <summary>交差点の見本の中心。</summary>
        /// <param name="place">0から数えた番号。</param>
        public static Vector3 JunctionCenter(int place) => new Vector3(
            place % JunctionsInLine * JunctionSpacing, 0, JunctionLine - place / JunctionsInLine * JunctionSpacing);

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

            AddJunctions(component);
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

        /// <summary>十字、信号に変えた丁字、斜め、5本の端、立体交差、信号に変えた近い2か所、歩道のない十字、歩道のない2車線どうし、
        /// 途中の押しボタン式の横断歩道、手で「止まれ」に変えた十字、古い型の信号の十字（横型、縦型）。</summary>
        private static void AddJunctions(RoadNetworkComponent component)
        {
            Cross(0, "city-avenue", "city-two-lane", 90);
            int tee = Add(1, "city-two-lane", new Vector3(-35, 0, 0), new Vector3(35, 0, 0));
            Add(1, "residential", Vector3.zero, new Vector3(0, 0, -35));
            int slanted = Cross(2, "city-two-lane", "city-two-lane", 60);
            for (int i = 0; i < 5; i++)
            {
                // 同じ種類の端が2つだけ集まると、1本の道路になる。
                Add(3, i % 2 == 0 ? "city-two-lane" : "residential", Vector3.zero, Direction(i * 72) * 35);
            }

            Add(4, "city-two-lane", new Vector3(0, 0, -35), new Vector3(0, 0, 35));
            Add(4, "city-two-lane", new Vector3(-35, 6, 0), new Vector3(35, 6, 0));
            int near = Add(5, "city-two-lane", new Vector3(-35, 0, 0), new Vector3(35, 0, 0));
            Add(5, "residential", new Vector3(-6, 0, 0), new Vector3(-6, 0, -35));
            Add(5, "residential", new Vector3(6, 0, 0), new Vector3(6, 0, -35));
            Cross(6, "rural-two-lane", "rural-narrow", 90);
            Cross(7, "rural-two-lane", "rural-two-lane", 90);
            int avenue = Add(8, "city-avenue", new Vector3(-35, 0, 0), new Vector3(35, 0, 0));
            component.Edit(editor => editor.AddCrosswalk(avenue, 35));
            component.Edit(editor => editor.SetCrosswalkButton(component.Network.Crosswalks.Single().Id, true));
            int oldHorizontal = Cross(10, "city-two-lane", "city-two-lane", 90);
            int oldVertical = Cross(11, "city-two-lane", "city-two-lane", 90);
            int street = Cross(9, "city-two-lane", "city-two-lane", 90);
            SetControl(street, JunctionControl.Stop);
            SetControl(tee, JunctionControl.Signal);
            SetControl(near, JunctionControl.Signal);
            SetSignal(slanted, SignalStyle.Vertical, SignalAge.New);
            SetSignal(oldHorizontal, SignalStyle.Horizontal, SignalAge.Old);
            SetSignal(oldVertical, SignalStyle.Vertical, SignalAge.Old);

            void SetControl(int road, JunctionControl control)
            {
                int junction = component.Index.JunctionsOf(road).Single().Id;
                component.Edit(editor => editor.SetJunctionControl(junction, control));
            }

            void SetSignal(int road, SignalStyle style, SignalAge age)
            {
                int junction = component.Index.JunctionsOf(road).First().Id;
                component.Edit(editor => editor.SetSignal(junction, new SignalEdit { Style = style, Age = age }));
            }

            int Cross(int place, string first, string second, float degrees)
            {
                Add(place, first, new Vector3(0, 0, -35), new Vector3(0, 0, 35));
                return Add(place, second, Direction(degrees) * -35, Direction(degrees) * 35);
            }

            int Add(int place, string type, Vector3 start, Vector3 end)
            {
                Vector3 center = JunctionCenter(place);
                return component.AddRoad(type, new[] { center + start, center + end }).RoadId;
            }

            Vector3 Direction(float degrees) => Quaternion.Euler(0, degrees, 0) * Vector3.forward;
        }
    }
}
