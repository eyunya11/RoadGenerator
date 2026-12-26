using System;
using System.Collections.Generic;
using System.Linq;
using RoadGenerator.Core;
using RoadGenerator.UnityRuntime;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;
using Random = System.Random;

namespace RoadGenerator.DevTools
{
    /// <summary>パッケージに付ける、街路樹と街灯の簡単なモデルと、標識と信号のプレハブを作る。</summary>
    internal static class StandardObjectBuilder
    {
        private const string Folder = StandardAssetBuilder.Root + "/Objects/";

        /// <summary>画面の高さに占める割合が、これより小さくなったら描かない。</summary>
        private const float SmallestOnScreen = 0.01f;

        /// <summary>坂や道路の外で、根元が浮かないように地面の下へ延ばす長さ（m）。</summary>
        private const float Buried = 0.5f;

        /// <summary>標識を、粗い形に替えるときの、画面の高さに占める割合。</summary>
        private const float RoughSignOnScreen = 0.12f;

        /// <summary>灯器と押しボタンでは、もっと小さくなるまで描く。遠くの信号の色が見えるように。</summary>
        private const float SmallestHeadOnScreen = 0.003f;
        private const float RoughHeadOnScreen = 0.04f;

        /// <summary>灯りのつく材質。つけた色、消した色、古い型の消した色。</summary>
        private static readonly Dictionary<string, (string Lit, string Unlit, string OldUnlit)> LampColors =
            new Dictionary<string, (string Lit, string Unlit, string OldUnlit)>
            {
                ["LampGreen"] = ("#00C896", "#14211E", "#1E4F44"),
                ["LampYellow"] = ("#FFB000", "#25200F", "#6B5014"),
                ["LampRed"] = ("#F02020", "#271312", "#661C1A"),
                ["WalkGreen"] = ("#00C896", "#2C3634", "#1B3B34"),
                ["WalkRed"] = ("#F02020", "#3A2C2B", "#4A1716"),
                ["WalkFigureGreen"] = ("#FFEDCC", null, "#8A8F8A"),
                ["WalkFigureRed"] = ("#FFEDCC", null, "#8F8A88"),
            };

        private static readonly Dictionary<string, string> Colors = new Dictionary<string, string>
        {
            ["SignRed"] = "#C8161D", ["SignWhite"] = "#F2F2F0", ["SignGray"] = "#A3A8AB",
            ["SignalBody"] = "#B9BDBE", ["OldSignalBody"] = "#8F9A93", ["SignalPost"] = "#A9ADAF",
            ["SignalBlack"] = "#101112", ["ButtonBox"] = "#F0B400", ["ButtonRed"] = "#C81414",
        };

        public static void Build()
        {
            var set = StandardAssetBuilder.Load(
                StandardAssetBuilder.Root + "/RoadObjectSet.asset", ScriptableObject.CreateInstance<RoadObjectSet>);
            var fields = new SerializedObject(set);
            fields.FindProperty("_streetTree").objectReferenceValue = BuildTree();
            fields.FindProperty("_streetLight").objectReferenceValue = BuildLight();
            fields.FindProperty("_stopSign").objectReferenceValue = BuildSign("StopSign");
            fields.FindProperty("_stopSignEnglish").objectReferenceValue = BuildSign("StopSignEnglish");
            fields.FindProperty("_tallPost").objectReferenceValue = BuildPost("SignalTallPost", 0.095f);
            fields.FindProperty("_shortPost").objectReferenceValue = BuildPost("SignalShortPost", 0.055f);
            fields.FindProperty("_pushButton").objectReferenceValue = BuildHead("PushButton");
            fields.FindProperty("_carSignal").objectReferenceValue = BuildHead("CarSignal");
            fields.FindProperty("_carSignalVertical").objectReferenceValue = BuildHead("CarSignalVertical");
            fields.FindProperty("_walkSignal").objectReferenceValue = BuildHead("WalkSignal");
            fields.FindProperty("_oldCarSignal").objectReferenceValue = BuildHead("OldCarSignal");
            fields.FindProperty("_oldCarSignalVertical").objectReferenceValue = BuildHead("OldCarSignalVertical");
            fields.FindProperty("_oldWalkSignal").objectReferenceValue = BuildHead("OldWalkSignal");
            fields.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>高さ6 m。車道の上へ出る4.5 mより下では、葉を細くする。</summary>
        private static GameObject BuildTree()
        {
            var trunk = new List<Vector3>();
            AddRound(trunk, 8, 0, (0.14f, -Buried), (0.11f, 1.5f), (0.08f, 3.2f));
            var leaves = new List<Vector3>();
            AddRound(
                leaves, 10, 0.12f, (0, 2.55f), (0.5f, 2.72f), (0.72f, 3.3f), (0.75f, 4.45f), (0.9f, 4.7f),
                (0.8f, 5.3f), (0.48f, 5.8f), (0, 6));
            return Save("StreetTree", 0.14f, 6, ("Trunk", "#6B5442", trunk), ("Leaves", "#4F7040", leaves));
        }

        /// <summary>高さ8 m。腕が車道側へ1.5 m出る。</summary>
        private static GameObject BuildLight()
        {
            var pole = new List<Vector3>();
            AddRound(pole, 8, 0, (0.09f, -Buried), (0.05f, 7.9f), (0, 7.9f));
            AddBox(pole, new Vector3(0, 7.85f, 0.65f), new Vector3(0.07f, 0.07f, 1.3f));
            AddBox(pole, new Vector3(0, 7.94f, 1.2f), new Vector3(0.26f, 0.12f, 0.6f));
            var lamp = new List<Vector3>();
            AddBox(lamp, new Vector3(0, 7.87f, 1.22f), new Vector3(0.2f, 0.02f, 0.5f));
            return Save("StreetLight", 0.09f, 8, ("Pole", "#9DA3A6", pole), ("Lamp", "#F4F1DE", lamp));
        }

        private static GameObject BuildSign(string name) =>
            BuildModel(name, RoughSignOnScreen, SmallestOnScreen, model => AddPole(model, 0.03f));

        private static GameObject BuildPost(string name, float radius) =>
            BuildModel(name, RoughSignOnScreen, SmallestOnScreen, model => AddPole(model, radius));

        /// <summary>灯器か押しボタン。灯りがあれば、色を替える部品を付ける。</summary>
        private static GameObject BuildHead(string name) =>
            BuildModel(name, RoughHeadOnScreen, SmallestHeadOnScreen, model =>
            {
                Bounds bounds = model.GetComponentsInChildren<Renderer>()[0].bounds;
                var box = model.AddComponent<BoxCollider>();
                box.center = bounds.center;
                box.size = bounds.size;
                AddLamps(model, name.StartsWith("Old"));
            });

        private static void AddPole(GameObject model, float radius)
        {
            float top = model.GetComponentsInChildren<Renderer>()[0].bounds.max.y;
            var pole = model.AddComponent<CapsuleCollider>();
            pole.radius = radius;
            pole.height = top;
            pole.center = new Vector3(0, top / 2, 0);
        }

        private static void AddLamps(GameObject model, bool isOld)
        {
            (Renderer Renderer, int Index, string Name)[] lamps = model.GetComponentsInChildren<Renderer>()
                .SelectMany(part => part.sharedMaterials.Select((item, i) => (part, i, item.name.Replace("Old", ""))))
                .Where(lamp => LampColors.ContainsKey(lamp.Item3)).ToArray();
            if (lamps.Length == 0)
            {
                return;
            }

            var fields = new SerializedObject(model.AddComponent<SignalHead>());
            foreach (string color in new[] { "Green", "Yellow", "Red" })
            {
                (Renderer Renderer, int Index, string Name)[] group =
                    lamps.Where(lamp => lamp.Name.EndsWith(color)).ToArray();
                SerializedProperty list = fields.FindProperty("_" + color.ToLowerInvariant());
                list.arraySize = group.Length;
                for (int i = 0; i < group.Length; i++)
                {
                    SerializedProperty lamp = list.GetArrayElementAtIndex(i);
                    lamp.FindPropertyRelative("Renderer").objectReferenceValue = group[i].Renderer;
                    lamp.FindPropertyRelative("Index").intValue = group[i].Index;
                    lamp.FindPropertyRelative("Lit").objectReferenceValue = LoadLitMaterial(group[i].Name, isOld);
                    lamp.FindPropertyRelative("Unlit").objectReferenceValue =
                        group[i].Renderer.sharedMaterials[group[i].Index];
                }
            }

            fields.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>光る材質。書き出したアプリでも光るように、アセットとして保存する。</summary>
        private static Material LoadLitMaterial(string name, bool isOld)
        {
            bool hasDots = !isOld && HasDots(name);
            string prefix = isOld ? "Old" : "";
            Material material = StandardAssetBuilder.LoadMaterial(
                $"{Folder}{prefix}{name}Lit.mat", LampColors[name].Lit);
            Color color = material.GetColor("_BaseColor");
            material.SetColor("_BaseColor", new Color(color.r * 0.3f, color.g * 0.3f, color.b * 0.3f));
            material.EnableKeyword("_EMISSION");
            // この印がないと、URPが材質を読み込み直したときに、光る設定を外す。
            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;
            material.SetColor("_EmissionColor", color.linear * (hasDots ? 1.5f : 1.3f));
            if (hasDots)
            {
                material.SetTexture("_EmissionMap", LoadDots());
            }

            return material;
        }

        /// <summary>灯りは、消した色にする。</summary>
        private static Material LoadPartMaterial(string name, bool isOld)
        {
            if (!LampColors.TryGetValue(name, out (string Lit, string Unlit, string OldUnlit) lamp))
            {
                return StandardAssetBuilder.LoadMaterial($"{Folder}{name}.mat", Colors[name]);
            }

            Material material = StandardAssetBuilder.LoadMaterial(
                $"{Folder}{(isOld ? "Old" : "")}{name}.mat", isOld ? lamp.OldUnlit : lamp.Unlit);
            if (!isOld && HasDots(name))
            {
                material.SetTexture("_BaseMap", LoadDots());
            }

            return material;
        }

        /// <summary>LEDの粒が見える灯りか。</summary>
        private static bool HasDots(string name) => name.StartsWith("Lamp");

        private static Texture LoadDots() => AssetDatabase.LoadAssetAtPath<Texture>(
            StandardAssetBuilder.Root + "/Models/SignalLed.png");

        /// <summary>
        /// tools/models のスクリプトで作った形に、材質、当たり判定、遠くで粗くする設定を付ける。
        /// </summary>
        /// <param name="rough">粗い形に替えるときの、画面の高さに占める割合。</param>
        /// <param name="smallest">これより小さくなったら描かない割合。</param>
        /// <param name="complete">形を入れたあとで、当たり判定などを付ける。</param>
        private static GameObject BuildModel(string name, float rough, float smallest, Action<GameObject> complete)
        {
            var source = AssetDatabase.LoadAssetAtPath<GameObject>($"{StandardAssetBuilder.Root}/Models/{name}.fbx");
            var model = new GameObject(name);
            try
            {
                var lods = new List<LOD>();
                foreach (float onScreen in new[] { rough, smallest })
                {
                    string part = $"_LOD{lods.Count}";
                    MeshFilter filter = source.GetComponentsInChildren<MeshFilter>()
                        .Single(item => item.name.EndsWith(part));
                    var child = new GameObject(filter.name);
                    child.transform.SetParent(model.transform, false);
                    child.transform.SetLocalPositionAndRotation(filter.transform.position, filter.transform.rotation);
                    child.transform.localScale = filter.transform.lossyScale;
                    child.AddComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
                    var renderer = child.AddComponent<MeshRenderer>();
                    renderer.sharedMaterials = filter.GetComponent<Renderer>().sharedMaterials
                        .Select(item => LoadPartMaterial(item.name, name.StartsWith("Old"))).ToArray();
                    lods.Add(new LOD(onScreen, new Renderer[] { renderer }));
                }

                complete(model);
                var group = model.AddComponent<LODGroup>();
                group.SetLODs(lods.ToArray());
                group.RecalculateBounds();
                return PrefabUtility.SaveAsPrefabAsset(model, Folder + name + ".prefab");
            }
            finally
            {
                Object.DestroyImmediate(model);
            }
        }

        /// <summary>上から見て丸い形を足す。面ごとに頂点を分け、角張った見た目にする。</summary>
        /// <param name="roughness">半径を縮めるむらの大きさ。0なら、きれいな円。</param>
        private static void AddRound(
            List<Vector3> triangles, int sides, float roughness, params (float Radius, float Height)[] rings)
        {
            var random = new Random(3);
            Vector3[][] points = rings.Select(ring => Enumerable.Range(0, sides).Select(i =>
            {
                float radius = ring.Radius * (1 - roughness * (float)random.NextDouble());
                float angle = 2 * Mathf.PI * i / sides;
                return new Vector3(radius * Mathf.Sin(angle), ring.Height, radius * Mathf.Cos(angle));
            }).ToArray()).ToArray();
            for (int ring = 1; ring < rings.Length; ring++)
            {
                for (int i = 0; i < sides; i++)
                {
                    int next = (i + 1) % sides;
                    AddTriangle(triangles, points[ring - 1][i], points[ring][next], points[ring][i]);
                    AddTriangle(triangles, points[ring - 1][i], points[ring - 1][next], points[ring][next]);
                }
            }
        }

        private static void AddBox(List<Vector3> triangles, Vector3 center, Vector3 size)
        {
            foreach (Vector3 normal in new[]
            {
                Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back,
            })
            {
                Vector3 up = Mathf.Abs(normal.y) > 0 ? Vector3.forward : Vector3.up;
                Vector3 side = Vector3.Cross(up, normal);
                Vector3 At(int x, int y) => center + Vector3.Scale(normal + side * x + up * y, size / 2);
                AddTriangle(triangles, At(-1, -1), At(-1, 1), At(1, 1));
                AddTriangle(triangles, At(-1, -1), At(1, 1), At(1, -1));
            }
        }

        private static void AddTriangle(List<Vector3> triangles, Vector3 a, Vector3 b, Vector3 c)
        {
            if (Vector3.Cross(b - a, c - a).sqrMagnitude > 1e-12f)
            {
                triangles.AddRange(new[] { a, b, c });
            }
        }

        private static GameObject Save(
            string name, float radius, float height, params (string Name, string Color, List<Vector3> Triangles)[] parts)
        {
            Mesh mesh = StandardAssetBuilder.Load(Folder + name + "Mesh.asset", () => new Mesh());
            mesh.Clear();
            mesh.SetVertices(parts.SelectMany(part => part.Triangles).ToList());
            mesh.subMeshCount = parts.Length;
            int start = 0;
            for (int i = 0; i < parts.Length; i++)
            {
                mesh.SetTriangles(Enumerable.Range(start, parts[i].Triangles.Count).ToArray(), i);
                start += parts[i].Triangles.Count;
            }

            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);

            var model = new GameObject(name);
            try
            {
                model.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = model.AddComponent<MeshRenderer>();
                renderer.sharedMaterials = parts
                    .Select(part => StandardAssetBuilder.LoadMaterial(Folder + part.Name + ".mat", part.Color)).ToArray();
                var trunk = model.AddComponent<CapsuleCollider>();
                trunk.radius = radius;
                trunk.height = height;
                trunk.center = new Vector3(0, height / 2, 0);
                var group = model.AddComponent<LODGroup>();
                group.SetLODs(new[] { new LOD(SmallestOnScreen, new Renderer[] { renderer }) });
                group.RecalculateBounds();
                return PrefabUtility.SaveAsPrefabAsset(model, Folder + name + ".prefab");
            }
            finally
            {
                Object.DestroyImmediate(model);
            }
        }
    }
}
