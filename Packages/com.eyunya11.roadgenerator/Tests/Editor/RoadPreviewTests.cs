using System;
using System.Diagnostics;
using System.Linq;
using NUnit.Framework;
using RoadGenerator.Core;
using RoadGenerator.UnityRuntime;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace RoadGenerator.UnityEditorTools.Tests
{
    public class RoadPreviewTests
    {
        private static readonly RoadTypeLibrary Types = new RoadTypeLibrary(StandardRoadTypes.All);

        private RoadNetworkComponent _component;
        private int _first;

        [SetUp]
        public void SetUp()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            _component = RoadTestScene.Show(RoadTestScene.TwoRoads());
            _first = _component.Network.Roads[0].Id;
        }

        [TearDown]
        public void TearDown() => EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        [Test]
        public void Preview_ShowsTheResultWithoutChangingTheData()
        {
            EditorSceneManager.SaveScene(_component.gameObject.scene, ScenePath);
            try
            {
                string before = JsonUtility.ToJson(_component);
                Transform other = RoadTestScene.Roads(_component)[1];
                ShowLonger(160);

                Assert.That(VisibleBounds().max.x, Is.EqualTo(160).Within(0.01f));
                Assert.That(JsonUtility.ToJson(_component), Is.EqualTo(before));
                Assert.That(_component.gameObject.scene.isDirty, Is.False);
                Assert.That(other.gameObject.activeInHierarchy);
                Assert.That(_component.GetComponentsInChildren<MeshCollider>(), Has.Length.EqualTo(1));

                _component.EndPreview();
                Assert.That(VisibleBounds().max.x, Is.EqualTo(80).Within(0.01f));
                Assert.That(_component.gameObject.scene.isDirty, Is.False);
            }
            finally
            {
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                UnityEditor.AssetDatabase.DeleteAsset(ScenePath);
            }
        }

        [Test]
        public void EndPreview_PutsEverythingBack()
        {
            int meshes = RoadTestScene.MeshCount;
            Transform[] parts = _component.GetComponentsInChildren<Transform>();
            for (int i = 0; i < 30; i++)
            {
                ShowLonger(100 + i);
            }

            Assert.That(RoadTestScene.MeshCount, Is.LessThan(meshes * 2));
            _component.EndPreview();
            _component.EndPreview();
            Assert.That(RoadTestScene.MeshCount, Is.EqualTo(meshes));
            Assert.That(_component.GetComponentsInChildren<Transform>(), Is.EquivalentTo(parts));
        }

        [Test]
        public void NextPreview_ShowsRoadsThatNoLongerChange()
        {
            ShowLonger(160);
            RoadNetwork edited = _component.Network.Clone();
            _component.ShowPreview(edited, Array.Empty<int>());

            Assert.That(RoadTestScene.Road(_component, _first).gameObject.activeInHierarchy);
            Assert.That(RoadTestScene.Roads(_component), Has.Length.EqualTo(2));
        }

        [Test]
        public void RemovedRoad_IsHidden()
        {
            RoadNetwork edited = _component.Network.Clone();
            new RoadNetworkEditor(edited, Types).RemoveRoad(_first);
            _component.ShowPreview(edited, new[] { _first });

            Assert.That(VisibleBounds().min.z, Is.GreaterThan(50));
        }

        [TestCase("rebuild")]
        [TestCase("disable")]
        [TestCase("edit")]
        public void OtherChanges_EndThePreview(string change)
        {
            ShowLonger(160);
            switch (change)
            {
                case "rebuild":
                    _component.RebuildAll();
                    break;
                case "disable":
                    _component.enabled = false;
                    Assert.That(RoadTestScene.Roads(_component), Is.Empty);
                    _component.enabled = true;
                    break;
                case "edit":
                    _component.AddRoad(
                        RoadTestScene.City, new[] { new Vector3(0, 0, 200), new Vector3(50, 0, 200) });
                    break;
            }

            Assert.That(VisibleBounds().max.x, Is.EqualTo(80).Within(0.01f));
            Assert.That(RoadTestScene.Roads(_component), Has.Length.EqualTo(change == "edit" ? 3 : 2));
        }

        [Test]
        public void DisabledNetwork_ShowsNoPreview()
        {
            _component.enabled = false;
            ShowLonger(160);
            Assert.That(RoadTestScene.Roads(_component), Is.Empty);
        }

        [Test]
        public void Index_FollowsTheNetwork()
        {
            EditResult added = _component.AddRoad(
                RoadTestScene.City, new[] { new Vector3(0, 0, 200), new Vector3(50, 0, 200) });
            Assert.That(_component.Index.Shape(added.RoadId).Length, Is.EqualTo(50).Within(1e-6));
            Assert.That(_component.Index.HalfWidth(added.RoadId), Is.EqualTo(5.5));

            int end = _component.Network.FindRoad(added.RoadId).EndNodeId;
            _component.Edit(editor => editor.MoveNode(end, new Vec3(70, 0, 200)));
            Assert.That(_component.Index.Shape(added.RoadId).Length, Is.EqualTo(70).Within(1e-6));

            var catalog = ScriptableObject.CreateInstance<RoadTypeCatalog>();
            _component.Types = catalog;
            Assert.That(_component.Index.HalfWidth(added.RoadId), Is.EqualTo(2));
        }

        [Test]
        public void IsRoad_KnowsItsOwnColliders()
        {
            var ground = new GameObject("Ground").AddComponent<BoxCollider>();

            Assert.That(RoadNetworkComponent.IsRoad(_component.GetComponentInChildren<MeshCollider>()), Is.True);
            Assert.That(RoadNetworkComponent.IsRoad(ground), Is.False);
        }

        [Test]
        public void OneKilometre_IsPreviewedQuickly()
        {
            RoadNetwork network = RoadTestScene.Network(
                RoadTestScene.City, Enumerable.Range(0, 12).Select(i => new Vec3(i * 85, 0, i % 2 * 35)).ToArray());
            _component.Network = network;
            var times = new double[9];
            for (int i = 0; i < times.Length; i++)
            {
                var watch = Stopwatch.StartNew();
                _component.ShowPreview(network, new[] { network.Roads[0].Id });
                times[i] = watch.Elapsed.TotalMilliseconds;
            }

            Array.Sort(times);
            TestContext.WriteLine($"1 km、角10個の仮の表示: {times[4]:F1} ms");
            Assert.That(times[4], Is.LessThan(100));
        }

        private const string ScenePath = "Assets/RoadPreviewTests.unity";

        /// <summary>1本目の終点を動かした仮の表示を出す。</summary>
        private void ShowLonger(double x)
        {
            RoadNetwork edited = _component.Network.Clone();
            var editor = new RoadNetworkEditor(edited, Types);
            editor.MoveNode(edited.FindRoad(_first).EndNodeId, new Vec3(x, 0, 0));
            _component.ShowPreview(edited, editor.ChangedRoadIds);
        }

        private Bounds VisibleBounds()
        {
            MeshRenderer[] renderers = _component.GetComponentsInChildren<MeshRenderer>();
            Bounds bounds = renderers[0].bounds;
            foreach (MeshRenderer renderer in renderers)
            {
                bounds.Encapsulate(renderer.bounds);
            }

            return bounds;
        }
    }
}
