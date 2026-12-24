using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using RoadGenerator.Core;
using RoadGenerator.UnityRuntime;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace RoadGenerator.UnityEditorTools.Tests
{
    public class RoadNetworkComponentTests
    {
        private const string ScenePath = "Assets/RoadNetworkComponentTests.unity";
        private const string PrefabPath = "Assets/RoadNetworkComponentTests.prefab";
        private int _meshesBefore;

        [SetUp]
        public void SetUp()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            _meshesBefore = RoadTestScene.MeshCount;
        }

        [TearDown]
        public void TearDown()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            AssetDatabase.DeleteAsset(ScenePath);
            AssetDatabase.DeleteAsset(PrefabPath);
            Assert.That(RoadTestScene.MeshCount, Is.EqualTo(_meshesBefore), "シーンを閉じたあとに残ったメッシュ");
        }

        [Test]
        public void Road_IsSplitIntoChunksWithThreeLevels()
        {
            RoadNetworkComponent component = RoadTestScene.Show(Straight(250));
            LODGroup[] chunks = RoadTestScene.Chunks(component);

            Assert.That(RoadTestScene.Roads(component), Has.Length.EqualTo(1));
            Assert.That(chunks, Has.Length.EqualTo(3));
            foreach (LODGroup chunk in chunks)
            {
                LOD[] levels = chunk.GetLODs();
                Assert.That(levels.Select(level => level.renderers.Length), Is.EqualTo(new[] { 1, 1, 1 }));
                Assert.That(levels[2].screenRelativeTransitionHeight, Is.Zero);
            }

            LOD[] first = chunks[0].GetLODs();
            float tangent = Mathf.Tan(30 * Mathf.Deg2Rad);
            Assert.That(first[0].screenRelativeTransitionHeight,
                Is.EqualTo(chunks[0].size / (2 * 150 * tangent)).Within(1e-3f));
            Assert.That(first[1].screenRelativeTransitionHeight,
                Is.EqualTo(chunks[0].size / (2 * 500 * tangent)).Within(1e-3f));
        }

        [Test]
        public void LongChunks_KeepTheLevelsInOrder()
        {
            RoadNetworkComponent component = RoadTestScene.Show(Straight(2000));
            component.HasColliders = false;
            component.Quality = new MeshQuality { ChunkLength = 1000 };

            LOD[] levels = RoadTestScene.Chunks(component)[0].GetLODs();
            Assert.That(levels[0].screenRelativeTransitionHeight, Is.EqualTo(1));
            Assert.That(levels[1].screenRelativeTransitionHeight, Is.GreaterThan(0).And.LessThan(1));
        }

        [Test]
        public void WindingRoad_HasTheSameChunksAtEveryLevel()
        {
            RoadNetwork network = RoadTestScene.Network(
                RoadTestScene.City, Enumerable.Range(0, 12).Select(i => new Vec3(i * 85, i, i % 2 * 35)).ToArray());
            RoadNetworkComponent component = RoadTestScene.Show(network);
            LODGroup[] chunks = RoadTestScene.Chunks(component);

            Assert.That(chunks, Has.Length.GreaterThan(8));
            var types = new RoadTypeLibrary(StandardRoadTypes.All);
            Road road = network.Roads[0];
            RoadShape shape = RoadShapeBuilder.Build(network, road, types);
            MeshQuality[] qualities =
            {
                MeshQuality.Realistic, MeshQuality.Realistic.AtLevel(1), MeshQuality.Realistic.AtLevel(2),
                MeshQuality.Collision,
            };
            double[][] starts = qualities.Select(quality => RoadMeshBuilder
                .Build(shape, types.Find(road.TypeId), road.Ranges, quality).Chunks
                .Select(chunk => chunk.StartDistance).ToArray()).ToArray();
            Assert.That(starts[0], Has.Length.EqualTo(chunks.Length));
            Assert.That(starts, Is.All.EqualTo(starts[0]));
        }

        [Test]
        public void Materials_FollowTheSurfaces()
        {
            RoadNetwork network = Straight(50);
            RoadNetworkComponent component = RoadTestScene.Show(network);
            var types = new RoadTypeLibrary(StandardRoadTypes.All);
            RoadMeshChunk chunk = RoadMeshBuilder.Build(
                RoadShapeBuilder.Build(network, network.Roads[0], types), types.Find(RoadTestScene.City),
                network.Roads[0].Ranges, MeshQuality.Realistic).Chunks[0];

            Assert.That(
                RoadTestScene.Chunks(component)[0].GetLODs()[0].renderers[0].sharedMaterials,
                Is.EqualTo(chunk.Parts.Select(part => RoadTestScene.Materials.For(part.Surface))));
        }

        [Test]
        public void UnknownType_IsShownInTheMissingMaterial()
        {
            RoadNetwork network = Straight(50);
            network.Roads[0].TypeId = "unknown";
            RoadNetworkComponent component = RoadTestScene.Show(network);

            Assert.That(component.GetComponentsInChildren<Renderer>().SelectMany(r => r.sharedMaterials),
                Is.Not.Empty.And.All.EqualTo(RoadTestScene.Materials.Missing));
            Assert.That(component.Problems.Single().Kind, Is.EqualTo(NetworkProblemKind.MissingType));
            Assert.That(component.Network.Roads[0].TypeId, Is.EqualTo("unknown"));
        }

        [Test]
        public void WithoutAssets_RoadsAreStillShown()
        {
            RoadNetworkComponent component = RoadTestScene.Show(Straight(50));
            component.Materials = null;
            component.Types = null;

            Assert.That(RoadTestScene.Chunks(component), Has.Length.EqualTo(1));
            Assert.That(component.Problems, Is.Empty);
        }

        [Test]
        public void NewerData_IsNotShown()
        {
            RoadNetwork network = Straight(50);
            network.Version = RoadNetwork.CurrentVersion + 1;
            RoadNetworkComponent component = RoadTestScene.Show(network);

            Assert.That(RoadTestScene.Roads(component), Is.Empty);
            Assert.That(component.Problems.Single().Kind, Is.EqualTo(NetworkProblemKind.NewerVersion));
        }

        [Test]
        public void BrokenRoads_DoNotHideTheOthers()
        {
            RoadNetwork network = Straight(50);
            RoadTestScene.Add(network, RoadTestScene.City, new Vec3(0, 0, 100), new Vec3(50, 0, 100));
            network.Roads.Add(network.Roads[1].Clone());
            network.Roads[0].EndNodeId = 99;
            RoadNetworkComponent component = RoadTestScene.Show(network);

            Assert.That(RoadTestScene.Roads(component), Has.Length.EqualTo(1));
            Assert.That(component.Problems.Select(problem => problem.Kind), Is.EquivalentTo(
                new[] { NetworkProblemKind.DuplicateId, NetworkProblemKind.MissingNode }));
        }

        [Test]
        public void FarRoad_IsPlacedWithinACentimetre()
        {
            RoadNetworkComponent component = RoadTestScene.Show(RoadTestScene.Network(
                RoadTestScene.City, new Vec3(100000.123, 5, 100000.456), new Vec3(100050, 5, 100000.456)));
            Vector3 position = RoadTestScene.Roads(component)[0].localPosition;

            Assert.That(position.x, Is.EqualTo(100000.123).Within(0.01));
            Assert.That(position.y, Is.EqualTo(5).Within(0.01));
            Assert.That(position.z, Is.EqualTo(100000.456).Within(0.01));
        }

        [Test]
        public void SavedScene_HasOnlyTheData_AndShowsTheSameRoads()
        {
            RoadNetworkComponent component = RoadTestScene.Show(Straight(250));
            string expected = JsonUtility.ToJson(component.Network);
            EditorSceneManager.SaveScene(SceneManager.GetActiveScene(), ScenePath);
            string text = File.ReadAllText(ScenePath);
            EditorSceneManager.OpenScene(ScenePath);
            component = Object.FindFirstObjectByType<RoadNetworkComponent>();

            Assert.That(text, Does.Not.Contain("\nLODGroup:").And.Not.Contain("\nMesh:"));
            Assert.That(JsonUtility.ToJson(component.Network), Is.EqualTo(expected));
            Assert.That(RoadTestScene.Chunks(component), Has.Length.EqualTo(3));
        }

        [Test]
        public void Disabling_RemovesEverything_AndEnablingBringsItBack()
        {
            RoadNetworkComponent component = RoadTestScene.Show(Straight(250));
            component.enabled = false;
            Assert.That(RoadTestScene.Roads(component), Is.Empty);
            Assert.That(RoadTestScene.MeshCount, Is.EqualTo(_meshesBefore));

            component.enabled = true;
            Assert.That(RoadTestScene.Chunks(component), Has.Length.EqualTo(3));
            component.gameObject.SetActive(false);
            Assert.That(RoadTestScene.MeshCount, Is.EqualTo(_meshesBefore));
        }

        [Test]
        public void Copy_IsIndependent()
        {
            RoadNetworkComponent component = RoadTestScene.Show(Straight(250));
            RoadNetworkComponent copy = Object.Instantiate(component);

            Assert.That(RoadTestScene.Chunks(copy), Has.Length.EqualTo(3));
            Object.DestroyImmediate(copy.gameObject);
            Assert.That(component.GetComponentsInChildren<MeshFilter>().Select(filter => filter.sharedMesh).ToArray(),
                Has.Length.EqualTo(9).And.All.Not.Null);
        }

        [Test]
        public void DeletingAndUndoing_BringsTheRoadsBack()
        {
            RoadTestScene.Show(Straight(250));
            Undo.DestroyObjectImmediate(Object.FindFirstObjectByType<RoadNetworkComponent>().gameObject);
            Assert.That(RoadTestScene.MeshCount, Is.EqualTo(_meshesBefore));
            Undo.PerformUndo();
            var component = Object.FindFirstObjectByType<RoadNetworkComponent>();

            Assert.That(RoadTestScene.Roads(component), Has.Length.EqualTo(1));
            Assert.That(component.GetComponentsInChildren<MeshFilter>().Select(filter => filter.sharedMesh).ToArray(),
                Has.Length.EqualTo(9).And.All.Not.Null);
        }

        [Test]
        public void Prefab_HasNoGeneratedParts()
        {
            RoadNetworkComponent component = RoadTestScene.Show(Straight(50));
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(component.gameObject, PrefabPath);

            Assert.That(prefab.transform.childCount, Is.Zero);
            Assert.That(RoadTestScene.Roads(component), Has.Length.EqualTo(1));
        }

        [Test]
        public void RevertingAPrefab_LeavesNoMeshes()
        {
            RoadNetworkComponent component = RoadTestScene.Show(Straight(50));
            GameObject instance = component.gameObject;
            PrefabUtility.SaveAsPrefabAssetAndConnect(instance, PrefabPath, InteractionMode.AutomatedAction);
            instance.GetComponent<RoadNetworkComponent>().RebuildAll();
            int before = RoadTestScene.MeshCount;
            for (int i = 0; i < 3; i++)
            {
                instance.name = "Changed";
                PrefabUtility.RevertPrefabInstance(instance, InteractionMode.AutomatedAction);
            }

            Assert.That(RoadTestScene.MeshCount, Is.EqualTo(before));
        }

        [Test]
        public void NullValues_AreRefusedBeforeAnythingChanges()
        {
            RoadNetworkComponent component = RoadTestScene.Show(Straight(50));

            Assert.That(() => component.Network = null, Throws.ArgumentNullException);
            Assert.That(() => component.Quality = null, Throws.ArgumentNullException);
            Assert.That(component.Network.Roads, Has.Count.EqualTo(1));
            Assert.That(component.Quality, Is.Not.Null);
        }

        [Test]
        public void SharedNumberOfANodeAndARoad_IsExplained()
        {
            string roads = ProblemText.For(new NetworkProblem(NetworkProblemKind.DuplicateId, 3, 0));
            string both = ProblemText.For(new NetworkProblem(NetworkProblemKind.DuplicateId, 3, 3));

            Assert.That(roads, Does.Contain("先にある"));
            Assert.That(both, Does.Not.Contain("先にある"));
        }

        [Test]
        public void EveryProblem_HasAText()
        {
            foreach (NetworkProblemKind kind in Enum.GetValues(typeof(NetworkProblemKind)))
            {
                Assert.That(ProblemText.For(new NetworkProblem(kind, 12, 0)), Does.Contain("12"));
                Assert.That(ProblemText.For(new NetworkProblem(kind, 0, 34)), Does.Contain("34"));
            }
        }

        private static RoadNetwork Straight(double length) =>
            RoadTestScene.Network(RoadTestScene.City, new Vec3(0, 0, 0), new Vec3(length, 0, 0));
    }
}
