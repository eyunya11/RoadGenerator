using System.IO;
using System.Linq;
using System.Reflection;
using RoadGenerator.Core;
using RoadGenerator.UnityEditorTools;
using RoadGenerator.UnityRuntime;
using UnityEditor;
using UnityEditor.EditorTools;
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

            // 起動して最初の1枚は、光る面が写らない。
            Take("0-unused", Camera.main.transform.position, new Vector3(95, 0, 110));
            File.Delete($"{Folder}/0-unused.png");
            Take("1-overview", Camera.main.transform.position, new Vector3(95, 0, 110));
            Take("2-avenue", new Vector3(-9.5f, 1.6f, 20), new Vector3(-3, 0.5f, 45));
            TakeStreet("3-street");
            Take("4-kerb-gap", new Vector3(38.5f, 1.6f, 34), new Vector3(35.5f, 0, 44));
            Take("5-slope", new Vector3(75, 14, 230), new Vector3(135, 0, 300));
            Take("15-tree-lined", new Vector3(190, 9, -16), new Vector3(190, 1, 40));
            Take("16-sidewalk", new Vector3(180.4f, 1.6f, 14), new Vector3(181.5f, 2.6f, 40));
            Take("17-tree-lined-far", new Vector3(90, 70, -60), new Vector3(210, 0, 130));
            TakeJunctions();
            TakeSignals(component);
            component.Quality = MeshQuality.Simple;
            TakeStreet("6-street-simple");
            component.Quality = MeshQuality.Realistic;
            TakeDrawing(component, "7-drawing", false);
            TakeDrawing(component, "8-parallel", true);
            TakeEditing(component, "9-editing");
            TakeTidying(component, "10-tidying");
            TakeCrossing(component, "28-crossing");
            component.EndPreview();
            TakeEquipment(component, "33-equipment-panel", 9);
            TakeEquipment(component, "38-signal-panel", 11);
            TakeOverlaps(component, "29-overlaps");
            TakeRanges(component);
            TakeOneSided(component, "11-one-sided");
            TakeWindow(component, "12-window-standard", "city-two-lane");
            TakeWindow(component, "13-window-median", "city-avenue");
        }

        /// <summary>交差点の見本を、上からと、歩道に立った目の高さから撮る。</summary>
        private static void TakeJunctions()
        {
            string[] names =
            {
                "21-cross", "22-tee", "23-slanted", "24-five-ends", "25-overpass", "26-near", "27-rural",
                "30-rural-cross", "31-crosswalk", "32-stop", "34-old-signals", "35-old-vertical",
            };
            for (int i = 0; i < names.Length; i++)
            {
                Vector3 center = SampleSceneBuilder.JunctionCenter(i);
                Take($"{names[i]}-top", center + new Vector3(0, 42, -4), center);
                Take($"{names[i]}-eye", center + new Vector3(-15, 1.6f, -17), center + new Vector3(2, 0, 2));

                // 左側を走ってくる車の、運転席の高さ。
                Take(
                    $"{names[i]}-driver", center + new Vector3(-28, 1.2f, 1.75f), center + new Vector3(-4, 0.4f, 1.75f));
            }
        }

        /// <summary>停止線の運転席と、横断歩道の手前の歩道から見た信号と、夜の点滅を撮る。</summary>
        private static void TakeSignals(RoadNetworkComponent component)
        {
            foreach ((int place, string name) in new[]
            {
                (0, "avenue"), (1, "tee"), (2, "slanted"), (3, "five-ends"), (5, "near"), (8, "button"),
                (10, "old"), (11, "old-vertical"),
            })
            {
                Vector3 center = SampleSceneBuilder.JunctionCenter(place);
                TakeFromStopLine($"36-signal-{name}-stop-line", center);
                Take($"36-signal-{name}-walk", center + new Vector3(-9, 1.6f, -9), center + new Vector3(-7, 2.4f, 9));
            }

            // 時刻に合わせて色を変えるのは再生中だけなので、内部の処理を呼ぶ。点滅は0.5秒ごとに変わる。
            MethodInfo show = typeof(RoadNetworkComponent).GetMethod(
                "ShowSignals", BindingFlags.Instance | BindingFlags.NonPublic);
            const double threeAtNight = 3 * 60 * 60;
            foreach ((double seconds, string name) in new[] { (0.1, "on"), (0.6, "off") })
            {
                component.Signals.SetTimeOfDay(threeAtNight + seconds);
                show.Invoke(component, null);
                TakeFromStopLine($"37-night-{name}", SampleSceneBuilder.JunctionCenter(10));
            }

            component.RebuildAll();

            void TakeFromStopLine(string name, Vector3 center) =>
                Take(name, center + new Vector3(-16, 1.2f, 1.75f), center + new Vector3(8, 4, 3));
        }

        /// <summary>5本の道路を横切って引いている途中を撮る。</summary>
        private static void TakeCrossing(RoadNetworkComponent component, string name)
        {
            var draft = new RoadDraft { TypeId = "city-two-lane" };
            draft.Points.Add(new Vec3(-25, 0, 60));
            DrawingPreview preview = RoadDrawing.Preview(
                component.Network, component.TypeSource, draft, new Vec3(140, 0, 60));
            component.ShowPreview(preview.Network, preview.ChangedRoadIds);
            Take(name, new Vector3(60, 60, -5), new Vector3(60, 0, 62));
        }

        /// <summary>交わりを記録する前のデータで、重なりの印を撮る。</summary>
        private static void TakeOverlaps(RoadNetworkComponent component, string name)
        {
            component.Network.Crossings.Clear();
            component.RebuildAll();
            var view = EditorWindow.GetWindow<SceneView>();
            Selection.activeGameObject = component.gameObject;
            ActiveEditorTracker.sharedTracker.ForceRebuild();
            ToolManager.SetActiveTool<RoadDrawingTool>();
            view.position = new Rect(50, 50, 1300, 860);
            view.LookAt(
                SampleSceneBuilder.JunctionCenter(1), Quaternion.Euler(60, 0, 0), 70, false, true);
            TakePicture(view, name, 1300, 880);
            ToolManager.RestorePreviousPersistentTool();
            Selection.activeObject = null;
        }

        /// <summary>交差点の設備を変える欄と、口の番号を撮る。</summary>
        private static void TakeEquipment(RoadNetworkComponent component, string name, int place)
        {
            var view = EditorWindow.GetWindow<SceneView>();
            Selection.activeGameObject = component.gameObject;
            ActiveEditorTracker.sharedTracker.ForceRebuild();
            ToolManager.SetActiveTool<RoadDrawingTool>();
            Vector3 center = SampleSceneBuilder.JunctionCenter(place);
            RoadDrawingTool.Active.SelectedJunction.Select(component.Network.Crossings
                .OrderBy(crossing => (crossing.Position.ToVector3() - center).sqrMagnitude).First().Id);
            view.position = new Rect(50, 50, 1300, 860);
            view.LookAt(center, Quaternion.Euler(60, 0, 0), 25, false, true);
            TakePicture(view, name, 1300, 880);
            ToolManager.RestorePreviousPersistentTool();
            Selection.activeObject = null;
        }

        /// <summary>縁石なし、歩道なし、オレンジの中央線の範囲と、範囲を選んでいるときの画面を撮る。</summary>
        private static void TakeRanges(RoadNetworkComponent component)
        {
            int road = 0;
            component.Edit(editor =>
            {
                EditResult result = editor.AddRoad(
                    "city-two-lane", new[] { new Vec3(400, 0, 0), new Vec3(400, 0, 70), new Vec3(450, 0, 110) });
                road = result.RoadId;
                return result;
            });
            AddRange(new RoadRange { Start = 12, End = 22, Kind = RangeKind.NoKerb, Side = RoadSide.Left });
            AddRange(new RoadRange { Start = 30, End = 45, Kind = RangeKind.NoSidewalk, Side = RoadSide.Left });
            AddRange(new RoadRange
            {
                Start = 25, End = 60, Kind = RangeKind.CenterLine, Style = LineStyle.Solid, Color = LineColor.Orange,
            });
            Take("18-ranges", new Vector3(390, 7, 2), new Vector3(399, 0, 26));
            Take("19-kerb-drop", new Vector3(399, 1.6f, 6), new Vector3(396, 0, 16));

            var view = EditorWindow.GetWindow<SceneView>();
            Selection.activeGameObject = component.gameObject;
            ActiveEditorTracker.sharedTracker.ForceRebuild();
            ToolManager.SetActiveTool<RoadDrawingTool>();
            RoadDrawingTool.Active.Selection.SelectRange(component.Network, road, 0);
            view.position = new Rect(50, 50, 1300, 860);
            view.LookAt(new Vector3(400, 0, 36), Quaternion.Euler(60, 0, 0), 42, false, true);
            TakePicture(view, "20-range-tool", 1300, 880);
            ToolManager.RestorePreviousPersistentTool();
            Selection.activeObject = null;

            void AddRange(RoadRange range) => component.Edit(editor => editor.AddRange(road, range));
        }

        /// <summary>片側だけに歩道がある道路と、その左右を入れ替えた道路を撮る。</summary>
        private static void TakeOneSided(RoadNetworkComponent component, string name)
        {
            RoadType type = component.TypeSource.Find("city-two-lane").Clone();
            type.Id = "one-sided";
            type.Name = "片側だけ歩道";
            type.Ground.Bands.RemoveAt(0);
            var asset = ScriptableObject.CreateInstance<RoadTypeAsset>();
            asset.Type = type;
            var catalog = ScriptableObject.CreateInstance<RoadTypeCatalog>();
            catalog.Types.AddRange(component.Types.Types);
            catalog.Types.Add(asset);
            component.Types = catalog;
            component.Edit(editor => editor.AddRoad(type.Id, new[] { new Vec3(400, 0, 0), new Vec3(400, 0, 60) }));
            component.Edit(editor =>
            {
                int road = editor.AddRoad(type.Id, new[] { new Vec3(420, 0, 0), new Vec3(420, 0, 60) }).RoadId;
                return editor.Reverse(road);
            });
            Take(name, new Vector3(410, 14, -14), new Vector3(410, 0, 20));
            TakeWindow(component, "14-window-one-sided", type.Id);
        }

        /// <summary>種類を作る画面を撮る。</summary>
        private static void TakeWindow(RoadNetworkComponent component, string name, string typeId)
        {
            RoadTypeWindow window = RoadTypeWindow.Open(component, typeId);
            window.position = new Rect(50, 50, 620, 860);
            TakePicture(window, name, 620, 880);
            window.Close();
        }

        /// <summary>エディタの画面を撮る。画像にする公開の方法がないので、Unityの内部の処理を呼ぶ。</summary>
        private static void TakePicture(EditorWindow window, string name, int width, int height)
        {
            const BindingFlags hidden = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
            object view = typeof(EditorWindow).GetField("m_Parent", hidden).GetValue(window);
            for (int i = 0; i < 2; i++)
            {
                // Sceneの画面では、カメラの向きが1回遅れて変わる。
                view.GetType().GetMethod("RepaintImmediately", hidden, null, System.Type.EmptyTypes, null)
                    .Invoke(view, null);
            }

            var texture = new RenderTexture(width, height, 24);
            view.GetType().GetMethod("GrabPixels", hidden)
                .Invoke(view, new object[] { texture, new Rect(0, 0, texture.width, texture.height) });

            // 画面は、上下が逆に写る。
            var upright = new RenderTexture(texture.width, texture.height, 0);
            Graphics.Blit(texture, upright, new Vector2(1, -1), new Vector2(0, 1));
            Save(name, upright);
            Object.DestroyImmediate(texture);
            Object.DestroyImmediate(upright);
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
            camera.targetTexture = null;
            Save(name, texture);
        }

        private static void Save(string name, RenderTexture texture)
        {
            RenderTexture.active = texture;
            var image = new Texture2D(texture.width, texture.height);
            image.ReadPixels(new Rect(0, 0, texture.width, texture.height), 0, 0);
            File.WriteAllBytes($"{Folder}/{name}.png", image.EncodeToPNG());
            RenderTexture.active = null;
            Object.DestroyImmediate(image);
            Object.DestroyImmediate(texture);
        }
    }
}
