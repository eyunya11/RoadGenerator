using System.IO;
using RoadGenerator.Core;
using RoadGenerator.UnityRuntime;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace RoadGenerator.DevTools
{
    /// <summary>見本のシーンの写真を <c>UnityProject/Logs/photos</c> に撮る。シーンは保存しない。</summary>
    public static class ScenePhotographer
    {
        private const string Folder = "Logs/photos";
        private const int Width = 1600;
        private const int Height = 900;

        public static void TakeAll()
        {
            EditorSceneManager.OpenScene(SampleSceneBuilder.ScenePath);
            var component = Object.FindFirstObjectByType<RoadNetworkComponent>();
            Directory.CreateDirectory(Folder);

            Take("1-overview", Camera.main.transform.position, new Vector3(95, 0, 110));
            Take("2-avenue", new Vector3(-9.5f, 1.6f, 20), new Vector3(-3, 0.5f, 45));
            TakeStreet("3-street");
            Take("4-kerb-gap", new Vector3(38.5f, 1.6f, 34), new Vector3(35.5f, 0, 44));
            Take("5-slope", new Vector3(75, 14, 230), new Vector3(135, 0, 300));
            component.Quality = MeshQuality.Simple;
            TakeStreet("6-street-simple");
            component.Quality = MeshQuality.Realistic;
            TakeDrawing(component, "7-drawing", false);
            TakeDrawing(component, "8-parallel", true);
            component.EndPreview();
        }

        /// <summary>引いている途中の、仮の表示を撮る。</summary>
        private static void TakeDrawing(RoadNetworkComponent component, string name, bool isParallel)
        {
            var draft = new RoadDraft { TypeId = "city-two-lane", IsParallel = isParallel, ParallelGap = 13 };
            draft.Points.AddRange(new[] { new Vec3(400, 0, 0), new Vec3(480, 0, 0), new Vec3(500, 0, 70) });
            DrawingPreview preview = RoadDrawing.Preview(
                component.Network, component.TypeSource, draft, new Vec3(580, 0, 80));
            component.ShowPreview(preview.Network, preview.ChangedRoadIds);
            Take(name, new Vector3(440, 90, -60), new Vector3(490, 0, 35));
        }

        private static void TakeStreet(string name) => Take(name, new Vector3(33, 4, 30), new Vector3(39, 0, 58));

        private static void Take(string name, Vector3 position, Vector3 target)
        {
            Camera camera = Camera.main;
            camera.transform.position = position;
            camera.transform.LookAt(target);
            var texture = new RenderTexture(Width, Height, 24) { antiAliasing = 4 };
            camera.targetTexture = texture;
            camera.Render();
            RenderTexture.active = texture;
            var image = new Texture2D(Width, Height);
            image.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
            File.WriteAllBytes($"{Folder}/{name}.png", image.EncodeToPNG());
            camera.targetTexture = null;
            RenderTexture.active = null;
            Object.DestroyImmediate(image);
            Object.DestroyImmediate(texture);
        }
    }
}
