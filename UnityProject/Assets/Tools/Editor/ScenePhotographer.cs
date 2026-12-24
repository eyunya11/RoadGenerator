using System.IO;
using System.Linq;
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
            TakeEditing(component, "9-editing");
            TakeTidying(component, "10-tidying");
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

        /// <summary>まっすぐな所をつかんで曲げている途中と、制御点で直したカーブを撮る。</summary>
        private static void TakeEditing(RoadNetworkComponent component, string name)
        {
            RoadNetwork edited = component.Network.Clone();
            var editor = new RoadNetworkEditor(edited, component.TypeSource);
            int free = editor.AddRoad(
                "city-two-lane", new[] { new Vec3(400, 0, 0), new Vec3(480, 0, 0), new Vec3(480, 0, 90) }).RoadId;
            var selection = new RoadSelection();
            selection.Select(edited, RoadPointId.Corner(free, 0));
            RoadEditing.BeginFree(editor, RoadPointId.Corner(free, 0));
            RoadGrip handle = RoadGripFinder.GripsOf(new RoadIndex(edited, component.TypeSource), free, selection)
                .First(grip => grip.Kind == GripKind.FreeEnd);
            RoadEditing.Drag(editor, handle, selection, handle.Position + new Vec3(0, 0, -35), true);

            editor.AddRoad("city-two-lane", new[] { new Vec3(520, 0, 0), new Vec3(520, 0, 90) });
            selection.Clear();
            RoadGrip line = RoadGripFinder.Find(
                new RoadIndex(edited, component.TypeSource),
                new SnapQuery
                {
                    Ray = new Ray3(new Vec3(520, 50, 45), new Vec3(0, -1, 0)), Ground = new Vec3(520, 0, 45), Reach = 1,
                },
                selection);
            RoadEditing.Drag(editor, line, selection, new Vec3(550, 0, 40), true);
            component.ShowPreview(edited, editor.ChangedRoadIds);
            Take(name, new Vector3(470, 90, -60), new Vector3(490, 0, 35));
        }

        /// <summary>両端をなだらかにした坂、カーブでつないだ2本、平行なコピーを撮る。</summary>
        private static void TakeTidying(RoadNetworkComponent component, string name)
        {
            RoadNetwork edited = component.Network.Clone();
            var editor = new RoadNetworkEditor(edited, component.TypeSource);
            int slope = editor.AddRoad(
                "city-two-lane", new[] { new Vec3(400, 0, 0), new Vec3(400, 8, 120) }).RoadId;
            RoadTidying.Slope(editor, Path(slope), new SlopePlan { Kind = SlopeKind.EaseEnds });

            Road first = edited.FindRoad(editor.AddRoad(
                "city-two-lane", new[] { new Vec3(440, 0, 0), new Vec3(440, 0, 40) }).RoadId);
            Road second = edited.FindRoad(editor.AddRoad(
                "city-two-lane", new[] { new Vec3(480, 0, 0), new Vec3(480, 0, 40) }).RoadId);
            RoadTidying.Connect(editor, first.EndNodeId, second.EndNodeId, "city-two-lane");

            int bent = editor.AddRoad(
                "city-two-lane",
                new[] { new Vec3(520, 0, 0), new Vec3(520, 0, 60), new Vec3(580, 0, 90) }).RoadId;
            RoadTidying.CopyParallel(editor, Path(bent), new CopyPlan { Gap = 13 });
            component.ShowPreview(edited, editor.ChangedRoadIds);
            Take(name, new Vector3(470, 90, -80), new Vector3(490, 0, 35));

            RoadPath Path(int road)
            {
                var selection = new RoadSelection();
                selection.SelectRoad(edited, road);
                RoadPath.TryFind(new RoadIndex(edited, component.TypeSource), selection, out RoadPath path);
                return path;
            }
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
