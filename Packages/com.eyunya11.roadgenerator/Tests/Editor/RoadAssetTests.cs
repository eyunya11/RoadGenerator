using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using RoadGenerator.Core;
using RoadGenerator.UnityRuntime;
using UnityEditor;
using UnityEngine;

namespace RoadGenerator.UnityEditorTools.Tests
{
    public class RoadAssetTests
    {
        private const string Standard = "Packages/com.eyunya11.roadgenerator/Runtime/Unity/Standard/";
        private const string TemporaryPath = "Assets/RoadAssetTests.asset";

        [TearDown]
        public void TearDown() => AssetDatabase.DeleteAsset(TemporaryPath);

        [Test]
        public void StandardCatalog_MatchesTheStandardTypes()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<RoadTypeCatalog>(Standard + "RoadTypeCatalog.asset");

            Assert.That(
                catalog.Types.Select(asset => JsonUtility.ToJson(asset.Type)),
                Is.EqualTo(StandardRoadTypes.All.Select(type => JsonUtility.ToJson(type))));
        }

        [Test]
        public void StandardMaterials_CoverEverySurface()
        {
            var materials = AssetDatabase.LoadAssetAtPath<RoadMaterialSet>(Standard + "RoadMaterialSet.asset");
            var all = new List<Material> { materials.Missing };
            all.AddRange(Enum.GetValues(typeof(SurfaceKind)).Cast<SurfaceKind>().Select(materials.For));

            Assert.That(all, Has.All.Not.Null);
            Assert.That(all, Is.Unique);
        }

        [TestCase(RoadObjectKind.StreetTree, 6)]
        [TestCase(RoadObjectKind.StreetLight, 8)]
        public void StandardObjects_AreSimpleAndFit(RoadObjectKind kind, float height)
        {
            var set = AssetDatabase.LoadAssetAtPath<RoadObjectSet>(Standard + "RoadObjectSet.asset");
            GameObject model = set.For(kind);
            Mesh[] meshes = model.GetComponentsInChildren<MeshFilter>().Select(part => part.sharedMesh).ToArray();
            Vector3[] vertices = meshes.SelectMany(mesh => mesh.vertices).ToArray();

            Assert.That(meshes.Sum(mesh => mesh.triangles.Length / 3), Is.LessThanOrEqualTo(300));
            Assert.That(model.GetComponentInChildren<LODGroup>(), Is.Not.Null);
            Assert.That(model.GetComponentsInChildren<Collider>(), Has.Length.EqualTo(1));
            Assert.That(
                model.GetComponentsInChildren<Renderer>().SelectMany(part => part.sharedMaterials),
                Has.All.Not.Null);
            Assert.That(vertices.Max(vertex => vertex.y), Is.EqualTo(height).Within(0.01f));
            Assert.That(vertices.Min(vertex => vertex.y), Is.EqualTo(-0.5f).Within(0.01f));

            // 歩道の上は2.5 mまで、車道の上は4.5 mまで空ける（道路構造令12条）。
            Assert.That(vertices.Where(vertex => vertex.y < 2.5f).Max(Width), Is.LessThan(0.3f));
            Assert.That(vertices.Where(vertex => vertex.y < 4.5f).Max(Width), Is.LessThanOrEqualTo(0.75f));

            static float Width(Vector3 vertex) => new Vector2(vertex.x, vertex.z).magnitude;
        }

        [Test]
        public void StandardStopSigns_AreTwoKinds_ThatFit()
        {
            var set = AssetDatabase.LoadAssetAtPath<RoadObjectSet>(Standard + "RoadObjectSet.asset");
            GameObject[] signs =
            {
                set.For(JunctionObjectKind.StopSign), set.For(JunctionObjectKind.StopSignEnglish),
            };
            Assert.That(signs, Has.All.Not.Null);
            Assert.That(signs, Is.Unique);
            foreach (GameObject sign in signs)
            {
                LOD[] levels = sign.GetComponent<LODGroup>().GetLODs();
                Assert.That(levels, Has.Length.EqualTo(2));
                Assert.That(Triangles(levels[0]), Is.LessThanOrEqualTo(1500));
                Assert.That(Triangles(levels[1]), Is.LessThanOrEqualTo(100));
                Assert.That(sign.GetComponentsInChildren<Collider>(), Has.Length.EqualTo(1));
                Assert.That(
                    sign.GetComponentsInChildren<Renderer>().SelectMany(part => part.sharedMaterials),
                    Has.All.Not.Null);
                foreach (Bounds bounds in levels.Select(level => level.renderers.Single().bounds))
                {
                    Assert.That(bounds.max.y, Is.EqualTo(2.47f).Within(0.01f));
                    Assert.That(bounds.min.y, Is.EqualTo(-0.5f).Within(0.01f));
                    Assert.That(bounds.size.x, Is.EqualTo(0.73f).Within(0.01f), "角を丸めた、一辺80 cmの板");
                }
            }
        }

        [TestCase(JunctionObjectKind.TallPost, 600, 0, 7.5f)]
        [TestCase(JunctionObjectKind.ShortPost, 600, 0, 4f)]
        [TestCase(JunctionObjectKind.PushButton, 600, 0, 0)]
        [TestCase(JunctionObjectKind.CarSignal, 3000, 3, 0)]
        [TestCase(JunctionObjectKind.CarSignalVertical, 3000, 3, 0)]
        [TestCase(JunctionObjectKind.WalkSignal, 2000, 2, 0)]
        [TestCase(JunctionObjectKind.OldCarSignal, 3000, 3, 0)]
        [TestCase(JunctionObjectKind.OldCarSignalVertical, 3000, 3, 0)]
        [TestCase(JunctionObjectKind.OldWalkSignal, 2000, 2, 0)]
        public void StandardSignals_AreCompleteAndFit(
            JunctionObjectKind kind, int triangles, int lights, float height)
        {
            GameObject model = Signal(kind);
            LOD[] levels = model.GetComponent<LODGroup>().GetLODs();
            Assert.That(levels, Has.Length.EqualTo(2));
            Assert.That(Triangles(levels[0]), Is.LessThanOrEqualTo(triangles));
            Assert.That(Triangles(levels[1]), Is.LessThanOrEqualTo(150));
            Assert.That(model.GetComponentsInChildren<Collider>(), Has.Length.EqualTo(1));
            Renderer[] parts = model.GetComponentsInChildren<Renderer>();
            Assert.That(parts.SelectMany(part => part.sharedMaterials), Has.All.Not.Null);
            if (height > 0)
            {
                Assert.That(parts[0].bounds.max.y, Is.EqualTo(height).Within(0.02f));
            }

            GameObject copy = UnityEngine.Object.Instantiate(model);
            try
            {
                Assert.That(copy.GetComponent<SignalHead>() != null, Is.EqualTo(lights > 0));
                foreach (LOD level in copy.GetComponent<LODGroup>().GetLODs())
                {
                    Assert.That(LightsOf(copy, level.renderers.Single()), Is.EqualTo(lights), "色ごとに違う灯りがつく");
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(copy);
            }

            static int LightsOf(GameObject copy, Renderer part)
            {
                var lit = new HashSet<int>();
                foreach (SignalLight light in new[] { SignalLight.Green, SignalLight.Yellow, SignalLight.Red })
                {
                    if (copy.TryGetComponent(out SignalHead head))
                    {
                        head.Show(light, true);
                    }

                    int index = Array.FindIndex(part.sharedMaterials, item => item.IsKeywordEnabled("_EMISSION"));
                    if (index >= 0)
                    {
                        // どちらの印もないと、URPが材質を読み込み直したときに、光る設定を外す。
                        Assert.That(
                            part.sharedMaterials[index].globalIlluminationFlags
                                & MaterialGlobalIlluminationFlags.AnyEmissive,
                            Is.Not.EqualTo(MaterialGlobalIlluminationFlags.None));
                        lit.Add(index);
                    }
                }

                return lit.Count;
            }
        }

        [Test]
        public void StandardSignals_AreAllDifferent()
        {
            GameObject[] models = Enum.GetValues(typeof(JunctionObjectKind)).Cast<JunctionObjectKind>()
                .Select(Signal).ToArray();
            Assert.That(models, Has.All.Not.Null);
            Assert.That(models, Is.Unique);
        }

        /// <summary>歩道の上は2.5 mまで、車道の上は4.5 mまで空ける（道路構造令12条）。</summary>
        [TestCase(JunctionObjectKind.CarSignal, 4.5f)]
        [TestCase(JunctionObjectKind.OldCarSignal, 4.5f)]
        [TestCase(JunctionObjectKind.CarSignalVertical, 4.5f)]
        [TestCase(JunctionObjectKind.OldCarSignalVertical, 4.5f)]
        [TestCase(JunctionObjectKind.WalkSignal, 2.5f)]
        [TestCase(JunctionObjectKind.OldWalkSignal, 2.5f)]
        public void StandardSignals_AreHighEnough(JunctionObjectKind kind, float height)
        {
            foreach (Renderer part in Signal(kind).GetComponentsInChildren<Renderer>())
            {
                Assert.That(part.bounds.min.y, Is.GreaterThanOrEqualTo(height));
            }
        }

        private static GameObject Signal(JunctionObjectKind kind) =>
            AssetDatabase.LoadAssetAtPath<RoadObjectSet>(Standard + "RoadObjectSet.asset").For(kind);

        private static int Triangles(LOD level) =>
            level.renderers.Sum(part => part.GetComponent<MeshFilter>().sharedMesh.triangles.Length / 3);

        [Test]
        public void Find_SkipsEmptySlots_AndPrefersTheFirst()
        {
            RoadTypeAsset first = Create("a", "先");
            RoadTypeAsset second = Create("a", "後");
            var catalog = ScriptableObject.CreateInstance<RoadTypeCatalog>();
            catalog.Types.AddRange(new[] { null, first, second });

            Assert.That(catalog.Find("a").Name, Is.EqualTo("先"));
            Assert.That(catalog.Find("b"), Is.Null);
        }

        [Test]
        public void SavedType_KeepsItsNumbers()
        {
            RoadType type = StandardRoadTypes.All[0];
            type.Ground.Bands[0].Width = 3.1;
            type.Ground.KerbHeight = 1.0 / 3;
            string expected = JsonUtility.ToJson(type);
            RoadTypeAsset asset = Create("", "");
            asset.Type = type;
            AssetDatabase.CreateAsset(asset, TemporaryPath);
            AssetDatabase.SaveAssets();
            Resources.UnloadAsset(asset);
            AssetDatabase.ImportAsset(TemporaryPath, ImportAssetOptions.ForceUpdate);
            RoadType loaded = AssetDatabase.LoadAssetAtPath<RoadTypeAsset>(TemporaryPath).Type;

            Assert.That(JsonUtility.ToJson(loaded), Is.EqualTo(expected));
            Assert.That(loaded.Ground.KerbHeight, Is.EqualTo(1.0 / 3));
        }

        private static RoadTypeAsset Create(string id, string name)
        {
            var asset = ScriptableObject.CreateInstance<RoadTypeAsset>();
            asset.Type = new RoadType { Id = id, Name = name };
            return asset;
        }
    }
}
