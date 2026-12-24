using System;
using System.Collections;
using System.Diagnostics;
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
    public class RoadNetworkEditingTests
    {
        private const string TypePath = "Assets/RoadNetworkEditingTests.asset";

        [SetUp]
        public void SetUp() => EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        [TearDown]
        public void TearDown()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            AssetDatabase.DeleteAsset(TypePath);
        }

        [Test]
        public void Road_CanBeHit()
        {
            RoadTestScene.Show(RoadTestScene.Network(
                RoadTestScene.City, new Vec3(0, 3, 0), new Vec3(150, 3, 0)));
            Physics.SyncTransforms();

            // 車道の中央。当たり判定用の形には、横の傾きがない。
            foreach (float x in new[] { 20f, 130f })
            {
                Assert.That(Physics.Raycast(new Vector3(x, 50, 0), Vector3.down, out RaycastHit hit), Is.True);
                Assert.That(hit.point.y, Is.EqualTo(3).Within(0.01f));
                Assert.That(hit.collider.GetComponentInParent<RoadNetworkComponent>(), Is.Not.Null);
            }
        }

        [Test]
        public void Colliders_CanBeTurnedOff()
        {
            RoadNetwork network = RoadTestScene.TwoRoads();
            network.Roads[0].HasCollider = false;
            RoadNetworkComponent component = RoadTestScene.Show(network);
            Assert.That(component.GetComponentsInChildren<MeshCollider>(), Has.Length.EqualTo(1));

            component.HasColliders = false;
            Assert.That(component.GetComponentsInChildren<MeshCollider>(), Is.Empty);
            Assert.That(RoadTestScene.Roads(component), Has.Length.EqualTo(2));
        }

        [Test]
        public void AddRoad_ShowsTheRoad()
        {
            RoadNetworkComponent component = RoadTestScene.Show(new RoadNetwork());
            EditResult result = component.AddRoad(
                RoadTestScene.City, new[] { Vector3.zero, new Vector3(60, 0, 0), new Vector3(60, 0, 60) });

            Assert.That(result.Success, Is.True);
            Assert.That(RoadTestScene.Roads(component), Has.Length.EqualTo(1));
            Assert.That(component.Network.Roads.Single().Corners, Has.Count.EqualTo(1));
        }

        [Test]
        public void RefusedRoad_ChangesNothing()
        {
            RoadNetworkComponent component = RoadTestScene.Show(RoadTestScene.TwoRoads());
            Transform[] before = RoadTestScene.Roads(component);
            EditResult result = component.AddRoad(
                RoadTestScene.City, new[] { new Vector3(0, 0, 200), new Vector3(0.3f, 0, 200) });

            Assert.That(result.Error, Is.EqualTo(EditError.TooShort));
            Assert.That(RoadTestScene.Roads(component), Is.EqualTo(before));
        }

        [Test]
        public void MovingOneRoad_LeavesTheOtherAlone()
        {
            RoadNetworkComponent component = RoadTestScene.Show(RoadTestScene.TwoRoads());
            Transform[] before = RoadTestScene.Roads(component);
            component.Edit(editor => editor.MoveNode(component.Network.Roads[1].EndNodeId, new Vec3(80, 0, 120)));
            Transform[] after = RoadTestScene.Roads(component);

            Assert.That(after, Has.Length.EqualTo(2));
            Assert.That(after, Has.Member(before[0]));
            Assert.That(before[1] == null, Is.True);
        }

        [Test]
        public void RemovedRoad_Disappears()
        {
            RoadNetworkComponent component = RoadTestScene.Show(RoadTestScene.TwoRoads());
            Transform kept = RoadTestScene.Roads(component)[1];
            component.Edit(editor => editor.RemoveRoad(component.Network.Roads[0].Id));

            Assert.That(RoadTestScene.Roads(component), Is.EqualTo(new[] { kept }));
        }

        [Test]
        public void NewerData_CannotBeEdited()
        {
            RoadNetwork network = RoadTestScene.TwoRoads();
            network.Version = RoadNetwork.CurrentVersion + 1;
            RoadNetworkComponent component = RoadTestScene.Show(network);
            string before = JsonUtility.ToJson(component.Network);

            Assert.That(component.CanEdit, Is.False);
            Assert.That(
                () => component.AddRoad(RoadTestScene.City, new[] { Vector3.zero, Vector3.right * 50 }),
                Throws.InvalidOperationException);
            component.Rebuild(new[] { network.Roads[0].Id });
            Assert.That(JsonUtility.ToJson(component.Network), Is.EqualTo(before));
            Assert.That(RoadTestScene.Roads(component), Is.Empty);
        }

        [Test]
        public void EditingWhileDisabled_IsShownAfterEnabling()
        {
            RoadNetworkComponent component = RoadTestScene.Show(RoadTestScene.TwoRoads());
            component.enabled = false;
            component.AddRoad(RoadTestScene.City, new[] { new Vector3(0, 0, 200), new Vector3(50, 0, 200) });
            Assert.That(RoadTestScene.Roads(component), Is.Empty);

            component.enabled = true;
            Assert.That(RoadTestScene.Roads(component), Has.Length.EqualTo(3));
        }

        [Test]
        public void TwoEditsAtOnce_AreBothShown()
        {
            RoadNetworkComponent component = RoadTestScene.Show(RoadTestScene.TwoRoads());
            EditResult result = component.Edit(editor =>
            {
                editor.AddRoad(RoadTestScene.City, new[] { new Vec3(0, 0, 200), new Vec3(50, 0, 200) });
                return editor.RemoveRoad(99);
            });

            Assert.That(result.Success, Is.False);
            Assert.That(component.Network.Roads, Has.Count.EqualTo(3));
            Assert.That(RoadTestScene.Roads(component), Has.Length.EqualTo(3));
        }

        [Test]
        public void RepeatedIds_ShowEachRoadOnce()
        {
            RoadNetworkComponent component = RoadTestScene.Show(RoadTestScene.TwoRoads());
            int id = component.Network.Roads[0].Id;
            component.Rebuild(new[] { id, id });

            Assert.That(RoadTestScene.Roads(component), Has.Length.EqualTo(2));
        }

        [UnityTest]
        public IEnumerator Reset_ClearsTheRoads()
        {
            RoadNetworkComponent component = RoadTestScene.Show(RoadTestScene.TwoRoads());
            Unsupported.SmartReset(component);
            yield return null;

            Assert.That(component.Network.Roads, Is.Empty);
            Assert.That(RoadTestScene.Roads(component), Is.Empty);
        }

        [UnityTest]
        public IEnumerator ChangingTheLayer_ChangesTheRoads()
        {
            RoadNetworkComponent component = RoadTestScene.Show(RoadTestScene.TwoRoads());
            component.gameObject.layer = 8;
            EditorApplication.QueuePlayerLoopUpdate();
            yield return null;

            Assert.That(component.GetComponentsInChildren<Transform>().Select(part => part.gameObject.layer),
                Is.All.EqualTo(8));
        }

        [Test]
        public void FixingADisabledNetwork_ClearsTheProblems()
        {
            RoadNetwork network = RoadTestScene.TwoRoads();
            RoadNetworkComponent component = RoadTestScene.Show(network);
            component.Types = ScriptableObject.CreateInstance<RoadTypeCatalog>();
            component.enabled = false;
            Assert.That(component.Problems, Has.Count.EqualTo(2));

            var fields = new SerializedObject(component);
            fields.FindProperty("_types").objectReferenceValue = null;
            fields.ApplyModifiedProperties();
            Assert.That(component.Problems, Is.Empty);
        }

        [Test]
        public void TinyChunks_AreNotAcceptedInTheInspector()
        {
            RoadNetworkComponent component = RoadTestScene.Show(RoadTestScene.TwoRoads());
            var fields = new SerializedObject(component);
            fields.FindProperty("_quality.ChunkLength").doubleValue = 1;
            fields.ApplyModifiedProperties();

            Assert.That(component.Quality.ChunkLength, Is.EqualTo(10));
        }

        [UnityTest]
        public IEnumerator DeletingAType_ShowsTheMissingType()
        {
            var asset = ScriptableObject.CreateInstance<RoadTypeAsset>();
            asset.Type = StandardRoadTypes.All.Single(type => type.Id == RoadTestScene.City);
            AssetDatabase.CreateAsset(asset, TypePath);
            var catalog = ScriptableObject.CreateInstance<RoadTypeCatalog>();
            catalog.Types.Add(asset);
            RoadNetworkComponent component = RoadTestScene.Show(RoadTestScene.TwoRoads());
            component.Types = catalog;
            Assert.That(component.Problems, Is.Empty);

            AssetDatabase.DeleteAsset(TypePath);
            for (int i = 0; i < 3; i++)
            {
                yield return null;
            }

            Assert.That(component.Problems, Has.Count.EqualTo(2));
            Assert.That(Width(component), Is.EqualTo(4).Within(1e-3f));
        }

        [UnityTest]
        public IEnumerator Undo_BringsTheRoadsBack()
        {
            RoadNetworkComponent component = RoadTestScene.Show(RoadTestScene.TwoRoads());
            Undo.IncrementCurrentGroup();
            Undo.RecordObject(component, "道路を引く");
            component.AddRoad(RoadTestScene.City, new[] { new Vector3(0, 0, 200), new Vector3(50, 0, 200) });
            Undo.FlushUndoRecordObjects();
            Assert.That(RoadTestScene.Roads(component), Has.Length.EqualTo(3));

            Undo.PerformUndo();
            yield return null;
            Assert.That(component.Network.Roads, Has.Count.EqualTo(2));
            Assert.That(RoadTestScene.Roads(component), Has.Length.EqualTo(2));
        }

        [UnityTest]
        public IEnumerator Undo_RebuildsOnlyTheChangedRoad()
        {
            RoadNetworkComponent component = RoadTestScene.Show(RoadTestScene.TwoRoads());
            Transform other = RoadTestScene.Roads(component)[1];
            Vector3 size = RoadTestScene.Size(component, 0);
            int node = component.Network.Roads[0].EndNodeId;
            Undo.IncrementCurrentGroup();
            Undo.RecordObject(component, "道路を動かす");
            component.Edit(editor => editor.MoveNode(node, new Vec3(60, 0, 0)));
            Undo.FlushUndoRecordObjects();
            Transform moved = RoadTestScene.Road(component, component.Network.Roads[0].Id);
            Assert.That(RoadTestScene.Size(component, 0).x, Is.EqualTo(60).Within(0.01f));

            Undo.PerformUndo();
            yield return null;
            Assert.That(moved == null);
            Assert.That(RoadTestScene.Roads(component), Does.Contain(other));
            Assert.That(RoadTestScene.Size(component, 0), Is.EqualTo(size));

            Undo.PerformRedo();
            yield return null;
            Assert.That(RoadTestScene.Roads(component), Does.Contain(other));
            Assert.That(RoadTestScene.Size(component, 0).x, Is.EqualTo(60).Within(0.01f));
        }

        [UnityTest]
        public IEnumerator ChangedSettings_RebuildEveryRoad()
        {
            RoadNetworkComponent component = RoadTestScene.Show(RoadTestScene.TwoRoads());
            Transform[] before = RoadTestScene.Roads(component);
            var fields = new SerializedObject(component);
            fields.FindProperty("_hasColliders").boolValue = false;
            fields.ApplyModifiedProperties();
            yield return null;
            Assert.That(component.GetComponentsInChildren<MeshCollider>(true), Is.Empty);
            Assert.That(before.All(road => road == null));

            before = RoadTestScene.Roads(component);
            fields.FindProperty("_quality.CurveError").doubleValue = 0.05;
            fields.ApplyModifiedProperties();
            yield return null;
            Assert.That(before.All(road => road == null));
            Assert.That(RoadTestScene.Roads(component), Has.Length.EqualTo(2));
        }

        [UnityTest]
        public IEnumerator UndoingEnable_RemovesTheRoads()
        {
            RoadNetworkComponent component = RoadTestScene.Show(RoadTestScene.TwoRoads());
            component.enabled = false;
            Undo.IncrementCurrentGroup();
            Undo.RecordObject(component, "有効にする");
            component.enabled = true;
            Undo.FlushUndoRecordObjects();

            Undo.PerformUndo();
            yield return null;
            Assert.That(component.enabled, Is.False);
            Assert.That(RoadTestScene.Roads(component), Is.Empty);

            Undo.PerformRedo();
            yield return null;
            Assert.That(RoadTestScene.Roads(component), Has.Length.EqualTo(2));
        }

        [UnityTest]
        public IEnumerator UndoingAddComponent_RemovesTheRoads()
        {
            var roads = new GameObject("Roads");
            Undo.IncrementCurrentGroup();
            var component = Undo.AddComponent<RoadNetworkComponent>(roads);
            component.Network = RoadTestScene.TwoRoads();
            Undo.FlushUndoRecordObjects();

            Undo.PerformUndo();
            yield return null;
            Assert.That(component == null);
            Assert.That(RoadTestScene.Roads(roads.transform), Is.Empty);
        }

        [UnityTest]
        public IEnumerator UndoingACopy_LeavesNothingBehind()
        {
            RoadNetworkComponent component = RoadTestScene.Show(RoadTestScene.TwoRoads());
            int meshes = RoadTestScene.MeshCount;
            Undo.IncrementCurrentGroup();
            GameObject copy = Object.Instantiate(component.gameObject);
            Undo.RegisterCreatedObjectUndo(copy, "複製");
            Assert.That(RoadTestScene.Roads(copy.transform), Has.Length.EqualTo(2));

            Undo.PerformUndo();
            yield return null;
            Assert.That(copy == null);
            Assert.That(RoadTestScene.MeshCount, Is.EqualTo(meshes));
            LogAssert.NoUnexpectedReceived();

            Undo.PerformRedo();
            yield return null;
            Transform[] roads = Object.FindObjectsByType<RoadNetworkComponent>(FindObjectsSortMode.None)
                .SelectMany(RoadTestScene.Roads).ToArray();
            Assert.That(roads, Has.Length.EqualTo(4));
            Assert.That(RoadTestScene.MeshCount, Is.EqualTo(meshes * 2));
            LogAssert.NoUnexpectedReceived();
        }

        [UnityTest]
        public IEnumerator LostViews_AreMadeAgain()
        {
            RoadNetworkComponent component = RoadTestScene.Show(RoadTestScene.TwoRoads());
            Object.DestroyImmediate(RoadTestScene.Roads(component)[0].gameObject);
            var fields = new SerializedObject(component);
            fields.FindProperty("_network.NextId").intValue += 1;
            fields.ApplyModifiedProperties();
            yield return null;

            Assert.That(RoadTestScene.Roads(component), Has.Length.EqualTo(2));
        }

        [UnityTest]
        public IEnumerator ChangingAType_ChangesTheRoads()
        {
            var asset = ScriptableObject.CreateInstance<RoadTypeAsset>();
            asset.Type = StandardRoadTypes.All.Single(type => type.Id == "residential");
            AssetDatabase.CreateAsset(asset, TypePath);
            var catalog = ScriptableObject.CreateInstance<RoadTypeCatalog>();
            catalog.Types.Add(asset);
            RoadNetworkComponent component = RoadTestScene.Show(
                RoadTestScene.Network("residential", new Vec3(0, 0, 0), new Vec3(50, 0, 0)));
            component.Types = catalog;
            Assert.That(Width(component), Is.EqualTo(4).Within(1e-3f));

            var fields = new SerializedObject(asset);
            fields.FindProperty("_type.Ground.Bands").GetArrayElementAtIndex(0).FindPropertyRelative("Width")
                .doubleValue = 5;
            fields.ApplyModifiedProperties();
            yield return null;
            Assert.That(Width(component), Is.EqualTo(5).Within(1e-3f));
        }

        [Test]
        public void RepeatedMoves_DoNotPileUp()
        {
            RoadNetworkComponent component = RoadTestScene.Show(RoadTestScene.TwoRoads());
            int node = component.Network.Roads[1].EndNodeId;
            component.Edit(editor => editor.MoveNode(node, new Vec3(80, 0, 100)));
            int meshes = RoadTestScene.MeshCount;
            int objects = component.GetComponentsInChildren<Transform>(true).Length;
            for (int i = 0; i < 20; i++)
            {
                component.Edit(editor => editor.MoveNode(node, new Vec3(80, 0, 100 + i % 2)));
            }

            Assert.That(RoadTestScene.MeshCount, Is.EqualTo(meshes));
            Assert.That(component.GetComponentsInChildren<Transform>(true), Has.Length.EqualTo(objects));
        }

        [Test]
        public void OneKilometre_IsRebuiltQuickly()
        {
            RoadNetworkComponent component = RoadTestScene.Show(RoadTestScene.Network(
                RoadTestScene.City, Enumerable.Range(0, 12).Select(i => new Vec3(i * 85, 0, i % 2 * 35)).ToArray()));
            var times = new double[5];
            for (int i = 0; i < times.Length; i++)
            {
                var watch = Stopwatch.StartNew();
                component.RebuildAll();
                times[i] = watch.Elapsed.TotalMilliseconds;
            }

            Array.Sort(times);
            TestContext.WriteLine($"1 km、角10個、当たり判定と3段階の粗さ: {times[2]:F1} ms");
            Assert.That(times[2], Is.LessThan(500));
        }

        private static float Width(Component component) =>
            component.GetComponentInChildren<MeshFilter>().sharedMesh.bounds.size.z;
    }
}
