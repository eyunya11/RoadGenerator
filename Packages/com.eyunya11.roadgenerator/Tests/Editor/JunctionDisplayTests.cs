using System;
using System.Collections;
using System.Diagnostics;
using System.IO;
using System.Linq;
using NUnit.Framework;
using RoadGenerator.Core;
using RoadGenerator.UnityRuntime;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace RoadGenerator.UnityEditorTools.Tests
{
    public class JunctionDisplayTests
    {
        private const string Avenue = "city-avenue";
        private const string ScenePath = "Assets/JunctionDisplayTests.unity";

        [SetUp]
        public void SetUp() => EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        [TearDown]
        public void TearDown()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            AssetDatabase.DeleteAsset(ScenePath);
        }

        [UnityTest]
        public IEnumerator CrossingRoad_MakesAJunction_AndUndoRemovesIt()
        {
            RoadNetworkComponent component = RoadTestScene.Show(
                RoadTestScene.Network(Avenue, new Vec3(0, 0, -50), new Vec3(0, 0, 50)));
            Undo.IncrementCurrentGroup();
            Undo.RecordObject(component, "道路を引く");
            component.AddRoad(RoadTestScene.City, new[] { new Vector3(-50, 0, 0), new Vector3(50, 0, 0) });
            Undo.FlushUndoRecordObjects();
            AssertCrossed();

            Undo.PerformUndo();
            yield return null;
            Assert.That(RoadTestScene.Roads(component), Has.Length.EqualTo(1));
            Assert.That(RoadTestScene.Junctions(component), Is.Empty);
            Assert.That(HasRoadAt(component, Vector3.zero), "切れ目が残っている");

            Undo.PerformRedo();
            yield return null;
            AssertCrossed();

            void AssertCrossed()
            {
                Assert.That(RoadTestScene.Roads(component), Has.Length.EqualTo(2));
                Assert.That(RoadTestScene.Junctions(component), Has.Length.EqualTo(1));
                Assert.That(HasRoadAt(component, Vector3.zero), Is.False);
            }
        }

        [Test]
        public void MovingARoad_RebuildsOnlyWhatChanged()
        {
            RoadNetwork network = Crossed();
            RoadTestScene.Add(network, RoadTestScene.City, new Vec3(200, 0, 0), new Vec3(250, 0, 0));
            RoadTestScene.Add(network, "residential", new Vec3(200, 0, 60), new Vec3(250, 0, 60));
            RoadNetworkComponent component = RoadTestScene.Show(network);
            Transform junction = RoadTestScene.Junctions(component).Single();
            Transform[] roads = network.Roads.Select(road => RoadTestScene.Road(component, road.Id)).ToArray();

            component.Edit(editor => editor.MoveNode(network.Roads[2].EndNodeId, new Vec3(250, 0, 20)));
            Assert.That(junction != null);

            // 直角のまま遠くの端だけを動かすと、相手の口の位置は変わらない。
            component.Edit(editor => editor.MoveNode(network.Roads[1].EndNodeId, new Vec3(70, 0, 0)));
            Assert.That(roads[0] != null, "口の位置が変わらない道路を作り直した");
            Assert.That(junction == null);

            component.Edit(editor => editor.MoveNode(network.Roads[1].EndNodeId, new Vec3(70, 0, 40)));
            Assert.That(roads[0] == null, "相手の道路の口が、元の位置のまま");
            Assert.That(roads[3] != null);
            Assert.That(RoadTestScene.Junctions(component), Has.Length.EqualTo(1));
        }

        [Test]
        public void MergingAndSplitting_LeavesNoOldJunction()
        {
            RoadNetwork network = RoadTestScene.Network(RoadTestScene.City, new Vec3(-80, 0, 0), new Vec3(80, 0, 0));
            RoadTestScene.Add(network, RoadTestScene.City, new Vec3(0, 0, -50), new Vec3(0, 0, 50));
            RoadTestScene.Add(network, RoadTestScene.City, new Vec3(40, 0, -50), new Vec3(40, 0, 50));
            RoadNetworkComponent component = RoadTestScene.Show(network);
            Assert.That(RoadTestScene.Junctions(component), Has.Length.EqualTo(2));

            MoveLast(-32);
            Assert.That(RoadTestScene.Junctions(component), Has.Length.EqualTo(1));
            MoveLast(32);
            Assert.That(RoadTestScene.Junctions(component), Has.Length.EqualTo(2));

            void MoveLast(double x) => component.Edit(editor => editor.MovePoints(
                new[]
                {
                    RoadPointId.Node(network.Roads[2].StartNodeId), RoadPointId.Node(network.Roads[2].EndNodeId),
                },
                new Vec3(x, 0, 0)));
        }

        [Test]
        public void Rays_HitEverywhere_WithoutSteps()
        {
            RoadTestScene.Show(Crossed());
            Physics.SyncTransforms();
            for (float x = -12; x <= 12; x += 0.5f)
            {
                HeightAt(x, 0.3f);
                HeightAt(0.3f, x);
            }

            // 車道の中を、道路から交差点を通って、反対側の道路まで。
            AssertSmooth(along => new Vector2(4, along));
            AssertSmooth(along => new Vector2(along, 1.5f));

            static void AssertSmooth(Func<float, Vector2> path)
            {
                float before = HeightAt(path(-30).x, path(-30).y);
                for (float along = -30; along <= 30; along += 0.05f)
                {
                    float height = HeightAt(path(along).x, path(along).y);
                    Assert.That(height, Is.EqualTo(before).Within(0.005f), $"{path(along)}");
                    before = height;
                }
            }

            static float HeightAt(float x, float z)
            {
                Assert.That(Physics.Raycast(new Vector3(x, 50, z), Vector3.down, out RaycastHit hit), $"({x}, {z})");
                Assert.That(RoadNetworkComponent.IsRoad(hit.collider));
                return hit.point.y;
            }
        }

        [TestCase(true, true, true, true)]
        [TestCase(true, false, true, true)]
        [TestCase(false, false, true, false)]
        [TestCase(true, true, false, false)]
        public void Collider_FollowsTheRoads(bool first, bool second, bool all, bool expected)
        {
            RoadNetwork network = Crossed();
            network.Roads[0].HasCollider = first;
            network.Roads[1].HasCollider = second;
            RoadNetworkComponent component = RoadTestScene.Show(network);
            component.HasColliders = all;
            Assert.That(
                RoadTestScene.Junctions(component).Single().GetComponentsInChildren<MeshCollider>(),
                Has.Length.EqualTo(expected ? 1 : 0));
        }

        [Test]
        public void Preview_ShowsTheJunction_AndEndPreviewPutsEverythingBack()
        {
            RoadNetworkComponent component = RoadTestScene.Show(Crossed());
            string before = JsonUtility.ToJson(component);
            Transform[] parts = component.GetComponentsInChildren<Transform>();
            int meshes = RoadTestScene.MeshCount;

            RoadNetwork edited = component.Network.Clone();
            var editor = new RoadNetworkEditor(edited, component.TypeSource);
            editor.AddRoad(RoadTestScene.City, new[] { new Vec3(-50, 0, 30), new Vec3(50, 0, 30) });
            component.ShowPreview(edited, editor.ChangedRoadIds);
            Assert.That(Visible(component), Is.EquivalentTo(new[]
            {
                $"仮の道路 {edited.Roads[0].Id}", $"道路 {edited.Roads[1].Id}", $"仮の道路 {edited.Roads[2].Id}",
                $"仮の交差点 {edited.Crossings[0].Id}", $"仮の交差点 {edited.Crossings[1].Id}",
            }));

            // 斜めにすると、動かしていない相手の道路の口も変わる。
            edited = component.Network.Clone();
            editor = new RoadNetworkEditor(edited, component.TypeSource);
            editor.MoveNode(edited.Roads[1].EndNodeId, new Vec3(50, 0, 40));
            component.ShowPreview(edited, editor.ChangedRoadIds);
            Assert.That(Visible(component), Has.Length.EqualTo(3).And.All.StartsWith("仮の"));
            Assert.That(JsonUtility.ToJson(component), Is.EqualTo(before));

            component.EndPreview();
            Assert.That(component.GetComponentsInChildren<Transform>(), Is.EquivalentTo(parts));
            Assert.That(RoadTestScene.MeshCount, Is.EqualTo(meshes));
        }

        [Test]
        public void OldData_GetsJunctionsOnlyWhereRoadsAreJoined()
        {
            RoadNetwork network = Crossed();
            RoadTestScene.Add(network, "residential", new Vec3(0, 0, 35), new Vec3(40, 0, 35));
            network.Crossings.Clear();
            network.Version = 3;
            RoadNetworkComponent component = RoadTestScene.Show(network);
            Assert.That(
                RoadTestScene.Junctions(component).Select(junction => junction.name),
                Is.EqualTo(new[] { $"交差点 {network.Roads[2].StartNodeId}" }));
            Assert.That(component.Network.Version, Is.EqualTo(3));
        }

        [Test]
        public void SavedScene_HasNoJunctions_AndACopyHasItsOwn()
        {
            RoadNetworkComponent component = RoadTestScene.Show(Crossed());
            EditorSceneManager.SaveScene(component.gameObject.scene, ScenePath);
            Assert.That(File.ReadAllText(ScenePath).Split('\n').Count(line => line.StartsWith("GameObject:")),
                Is.EqualTo(1));

            EditorSceneManager.OpenScene(ScenePath);
            component = Object.FindFirstObjectByType<RoadNetworkComponent>();
            Assert.That(RoadTestScene.Junctions(component), Has.Length.EqualTo(1));
            RoadNetworkComponent copy = Object.Instantiate(component);
            Assert.That(RoadTestScene.Junctions(copy), Has.Length.EqualTo(1));
            Object.DestroyImmediate(copy.gameObject);
            Assert.That(
                RoadTestScene.Junctions(component).Single().GetComponentInChildren<MeshFilter>().sharedMesh != null);

            component.enabled = false;
            Assert.That(RoadTestScene.MeshCount, Is.Zero);
        }

        [Test]
        public void MissingTypes_UseTheMissingMaterial()
        {
            RoadNetwork network = Crossed();
            network.Roads[0].TypeId = network.Roads[1].TypeId = "none";
            RoadNetworkComponent component = RoadTestScene.Show(network);
            Assert.That(
                RoadTestScene.Junctions(component).Single().GetComponentsInChildren<MeshRenderer>()
                    .SelectMany(part => part.sharedMaterials),
                Is.Not.Empty.And.All.EqualTo(RoadTestScene.Materials.Missing));
        }

        [Test]
        public void FiveJunctions_ArePreviewedQuickly()
        {
            RoadNetwork network = RoadTestScene.Network(
                RoadTestScene.City, new Vec3(-500, 0, 0), new Vec3(0, 0, 60), new Vec3(500, 0, 0));
            foreach (int x in new[] { -400, -250, -100, 150, 300 })
            {
                RoadTestScene.Add(network, "residential", new Vec3(x, 0, -80), new Vec3(x, 0, 120));
            }

            RoadNetworkComponent component = RoadTestScene.Show(network);
            RoadNetworkMenu.FillObjects(component);
            Assert.That(RoadTestScene.Junctions(component), Has.Length.EqualTo(5));
            var times = new double[20];
            for (int i = 0; i < times.Length; i++)
            {
                var watch = Stopwatch.StartNew();
                EditPreview preview = RoadEditing.Preview(component.Network, component.TypeSource, editor =>
                    editor.MoveCorner(network.Roads[0].Id, 0, new Vec3(i, 0, 60 + i)));
                component.ShowPreview(preview.Network, preview.ChangedRoadIds);
                times[i] = watch.Elapsed.TotalMilliseconds;
            }

            Assert.That(RoadTestScene.Junctions(component), Has.Length.EqualTo(10));
            Array.Sort(times);
            TestContext.WriteLine($"1 km、交差点5つの、角を動かす仮の表示: {times[10]:F1} ms");
            Assert.That(times[10], Is.LessThan(100));
        }

        /// <summary>原点で直角に交わる、広い道路（南北）と街の2車線（東西）。</summary>
        private static RoadNetwork Crossed()
        {
            RoadNetwork network = RoadTestScene.Network(Avenue, new Vec3(0, 0, -50), new Vec3(0, 0, 50));
            RoadTestScene.Add(network, RoadTestScene.City, new Vec3(-50, 0, 0), new Vec3(50, 0, 0));
            return network;
        }

        private static string[] Visible(Component component) => component.transform.Cast<Transform>()
            .Where(part => part.gameObject.activeSelf).Select(part => part.name).ToArray();

        /// <summary>道路の表示の、いちばん細かい形に、この位置をおおう三角形があるか。</summary>
        private static bool HasRoadAt(Component component, Vector3 position) =>
            RoadTestScene.Roads(component).SelectMany(road => road.GetComponentsInChildren<MeshFilter>())
                .Where(part => part.name == "粗さ 0").Any(part =>
                {
                    Vector3[] vertices = part.sharedMesh.vertices.Select(part.transform.TransformPoint).ToArray();
                    int[] triangles = part.sharedMesh.triangles;
                    return Enumerable.Range(0, triangles.Length / 3).Any(i => Covers(
                        vertices[triangles[i * 3]], vertices[triangles[i * 3 + 1]], vertices[triangles[i * 3 + 2]]));
                });

        private static bool Covers(Vector3 a, Vector3 b, Vector3 c)
        {
            float first = Cross(a, b);
            float second = Cross(b, c);
            float third = Cross(c, a);
            return Mathf.Abs(first + second + third) > 1e-4f
                && (first >= 0 && second >= 0 && third >= 0 || first <= 0 && second <= 0 && third <= 0);

            static float Cross(Vector3 from, Vector3 to) => from.x * to.z - from.z * to.x;
        }
    }
}
