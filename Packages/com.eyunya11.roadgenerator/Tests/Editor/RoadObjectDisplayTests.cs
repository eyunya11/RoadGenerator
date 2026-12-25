using System;
using System.Collections.Generic;
using System.Diagnostics;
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
    public class RoadObjectDisplayTests
    {
        private const string ScenePath = "Assets/RoadObjectDisplayTests.unity";
        private const string PrefabPath = "Assets/RoadObjectDisplayTests.prefab";
        private const string Tree = "StreetTree";

        private RoadNetworkComponent _component;

        /// <summary>長さ100 mで、両側に街路樹が5本ずつある道路。</summary>
        [SetUp]
        public void SetUp()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RoadNetwork network = RoadTestScene.Network(RoadTestScene.City, new Vec3(0, 0, 0), new Vec3(100, 0, 0));
            network.Roads[0].Ranges.Add(Trees(0, 100, true));
            _component = RoadTestScene.Show(network);
            RoadNetworkMenu.FillObjects(_component);
        }

        [TearDown]
        public void TearDown()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            AssetDatabase.DeleteAsset(ScenePath);
            AssetDatabase.DeleteAsset(PrefabPath);
        }

        [Test]
        public void Trees_StandWhereTheyArePlaced()
        {
            Road road = _component.Network.Roads[0];
            IReadOnlyList<PlacedObject> placed = RoadObjectPlacer.Place(
                _component.Index.Shape(road.Id), _component.TypeSource.Find(road.TypeId), road.Ranges,
                _component.Quality);
            _component.transform.SetPositionAndRotation(new Vector3(5, 2, -8), Quaternion.Euler(0, 30, 0));
            Transform[] trees = Trees();

            Assert.That(trees, Has.Length.EqualTo(10));
            for (int i = 0; i < trees.Length; i++)
            {
                Vector3 position = _component.transform.TransformPoint(placed[i].Position.ToVector3());
                Vector3 toRoad = _component.transform.TransformDirection(
                    new Vector3((float)placed[i].ToRoad.X, 0, (float)placed[i].ToRoad.Z));
                Assert.That(Vector3.Distance(trees[i].position, position), Is.LessThan(1e-3f));
                Assert.That(Vector3.Dot(trees[i].forward, toRoad), Is.GreaterThan(0.9999f));
                Assert.That(Vector3.Dot(trees[i].up, Vector3.up), Is.GreaterThan(0.9999f));
            }
        }

        [Test]
        public void Editing_ChangesOnlyThatRoad()
        {
            int first = _component.Network.Roads[0].Id;
            int second = _component.AddRoad(
                RoadTestScene.City, new[] { new Vector3(0, 0, 50), new Vector3(100, 0, 50) }).RoadId;
            _component.Edit(editor => editor.AddRange(second, Trees(0, 100, true)));
            Transform kept = RoadTestScene.Road(_component, second);
            Assert.That(Trees(), Has.Length.EqualTo(20));

            _component.Edit(editor => editor.AddRange(first, Trees(25, 55, false)));
            Assert.That(Trees(), Has.Length.EqualTo(16));
            Assert.That(RoadTestScene.Road(_component, second), Is.SameAs(kept));

            _component.Edit(editor => editor.RemoveRoad(first));
            Assert.That(Trees(), Has.Length.EqualTo(10));
        }

        [Test]
        public void EveryPart_FollowsTheLayerAndIsNotSaved()
        {
            _component.gameObject.layer = 4;
            _component.RebuildAll();

            foreach (Transform part in Trees().SelectMany(tree => tree.GetComponentsInChildren<Transform>(true)))
            {
                Assert.That(part.gameObject.layer, Is.EqualTo(4));
                Assert.That(part.gameObject.hideFlags.HasFlag(HideFlags.DontSaveInEditor | HideFlags.DontSaveInBuild));
            }
        }

        [Test]
        public void Trunk_IsHitAsPartOfTheRoad()
        {
            Assert.That(HitsTheTrunk(), Is.True);

            _component.HasColliders = false;
            Assert.That(HitsTheTrunk(), Is.False);

            _component.HasColliders = true;
            _component.Network.Roads[0].HasCollider = false;
            _component.RebuildAll();
            Assert.That(HitsTheTrunk(), Is.False);

            bool HitsTheTrunk()
            {
                Physics.SyncTransforms();
                return Physics.Raycast(new Vector3(10, 1.5f, 20), Vector3.back, out RaycastHit hit, 30)
                    && Math.Abs(hit.point.z - 4.25f) < 0.5f && RoadNetworkComponent.IsRoad(hit.collider);
            }
        }

        [Test]
        public void ModelSet_CanBeReplacedOrMissing()
        {
            RoadObjectSet standard = _component.Objects;
            _component.Edit(editor =>
            {
                RoadRange lights = Trees(0, 100, true);
                lights.Object = RoadObjectKind.StreetLight;
                return editor.AddRange(_component.Network.Roads[0].Id, lights);
            });
            Assert.That(Models("StreetLight"), Has.Length.EqualTo(4));

            // 片方だけ空の組。
            var own = ScriptableObject.CreateInstance<RoadObjectSet>();
            var fields = new SerializedObject(own);
            fields.FindProperty("_streetTree").objectReferenceValue = standard.For(RoadObjectKind.StreetLight);
            fields.ApplyModifiedPropertiesWithoutUndo();
            _component.Objects = own;
            Assert.That(Trees(), Has.Length.EqualTo(10));
            Assert.That(Models("StreetLight"), Is.Empty);
            RoadNetworkMenu.FillObjects(_component);
            Assert.That(_component.Objects, Is.SameAs(own));

            _component.Objects = null;
            Assert.That(Trees(), Is.Empty);
            RoadNetworkMenu.FillObjects(_component);
            Assert.That(_component.Objects, Is.SameAs(standard));
            Assert.That(Trees(), Has.Length.EqualTo(10));
            Object.DestroyImmediate(own);
        }

        [Test]
        public void OwnModel_KeepsItsSizeAndTilt()
        {
            GameObject model = new GameObject("Model");
            model.transform.localScale = new Vector3(2, 3, 4);
            model.transform.localRotation = Quaternion.Euler(-90, 0, 0);
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(model, PrefabPath);
            Object.DestroyImmediate(model);
            var own = ScriptableObject.CreateInstance<RoadObjectSet>();
            var fields = new SerializedObject(own);
            fields.FindProperty("_streetTree").objectReferenceValue = prefab;
            fields.ApplyModifiedPropertiesWithoutUndo();
            _component.Objects = own;

            Assert.That(Trees()[0].localScale, Is.EqualTo(new Vector3(2, 3, 4)));
            Assert.That(Vector3.Dot(Trees()[0].forward, Vector3.up), Is.GreaterThan(0.9999f));
            _component.Objects = null;
            Object.DestroyImmediate(own);
        }

        [Test]
        public void OwnModel_IsShownAgainWhenItChanges()
        {
            var model = new GameObject("Model");
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(model, PrefabPath);
            Object.DestroyImmediate(model);
            var own = ScriptableObject.CreateInstance<RoadObjectSet>();
            var fields = new SerializedObject(own);
            fields.FindProperty("_streetTree").objectReferenceValue = prefab;
            fields.ApplyModifiedPropertiesWithoutUndo();
            _component.Objects = own;

            using (var scope = new PrefabUtility.EditPrefabContentsScope(PrefabPath))
            {
                scope.prefabContentsRoot.transform.localScale = new Vector3(2, 2, 2);
            }

            _component.SendMessage("Update");
            Assert.That(Trees(), Has.Length.EqualTo(10));
            Assert.That(Trees()[0].localScale, Is.EqualTo(new Vector3(2, 2, 2)));

            AssetDatabase.DeleteAsset(PrefabPath);
            _component.SendMessage("Update");
            Assert.That(Trees(), Is.Empty);
            _component.Objects = null;
            Object.DestroyImmediate(own);
        }

        [Test]
        public void Quality_TurnsThemOff()
        {
            _component.Quality = new MeshQuality { Objects = false };

            Assert.That(Trees(), Is.Empty);
        }

        [Test]
        public void MissingType_HasNone()
        {
            _component.Network.Roads[0].TypeId = "unknown";
            _component.RebuildAll();

            Assert.That(Trees(), Is.Empty);
        }

        [Test]
        public void SavingAndCopying_NeverDoublesThem()
        {
            EditorSceneManager.SaveScene(SceneManager.GetActiveScene(), ScenePath);
            Assert.That(File.ReadAllText(ScenePath), Does.Not.Contain(Tree));
            EditorSceneManager.OpenScene(ScenePath);
            _component = Object.FindFirstObjectByType<RoadNetworkComponent>();
            Assert.That(Trees(), Has.Length.EqualTo(10));

            RoadNetworkComponent copy = Object.Instantiate(_component);
            Assert.That(Trees(copy), Has.Length.EqualTo(10));
            Object.DestroyImmediate(copy.gameObject);
            Assert.That(Trees(), Has.Length.EqualTo(10));

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(_component.gameObject, PrefabPath);
            Assert.That(prefab.transform.childCount, Is.Zero);
            Assert.That(Trees(((GameObject)PrefabUtility.InstantiatePrefab(prefab)).transform), Has.Length.EqualTo(10));
        }

        [Test]
        public void Preview_ShowsThemWithoutColliders()
        {
            RoadNetwork edited = _component.Network.Clone();
            var editor = new RoadNetworkEditor(edited, _component.TypeSource);
            editor.AddRange(edited.Roads[0].Id, Trees(25, 55, false));
            _component.ShowPreview(edited, editor.ChangedRoadIds);
            Transform[] shown = Trees().Where(tree => tree.gameObject.activeInHierarchy).ToArray();
            Assert.That(shown, Has.Length.EqualTo(6));
            Assert.That(
                shown.SelectMany(tree => tree.GetComponentsInChildren<Collider>()).Any(part => part.enabled), Is.False);

            _component.EndPreview();
            Assert.That(Trees(), Has.Length.EqualTo(10));
        }

        [Test]
        public void OneKilometre_IsRebuiltQuickly()
        {
            RoadNetwork network = RoadTestScene.Network(
                RoadTestScene.City, Enumerable.Range(0, 12).Select(i => new Vec3(i * 85, 0, i % 2 * 35)).ToArray());
            _component.Network = network;
            double without = Measure();
            RoadRange lights = Trees(0, 2000, true);
            lights.Object = RoadObjectKind.StreetLight;
            network.Roads[0].Ranges.Add(Trees(0, 2000, true));
            network.Roads[0].Ranges.Add(lights);
            double with = Measure();

            TestContext.WriteLine(
                $"1 km、街路樹{Trees().Length}本、街灯{Models("StreetLight").Length}本: {without:F1} → {with:F1} ms");
            Assert.That(with, Is.LessThan(500));

            double Measure()
            {
                var times = new double[9];
                for (int i = 0; i < times.Length; i++)
                {
                    var watch = Stopwatch.StartNew();
                    _component.RebuildAll();
                    times[i] = watch.Elapsed.TotalMilliseconds;
                }

                Array.Sort(times);
                return times[times.Length / 2];
            }
        }

        private static RoadRange Trees(double start, double end, bool isOn) =>
            new RoadRange { Start = start, End = end, Kind = RangeKind.Objects, IsOn = isOn };

        private Transform[] Trees(Component parent = null) => Models(Tree, parent);

        private Transform[] Models(string name, Component parent = null) =>
            (parent != null ? parent : _component).GetComponentsInChildren<Transform>(true)
                .Where(part => part.name == name).ToArray();
    }
}
