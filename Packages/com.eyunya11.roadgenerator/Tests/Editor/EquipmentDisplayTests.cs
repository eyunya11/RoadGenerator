using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using RoadGenerator.Core;
using RoadGenerator.UnityRuntime;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace RoadGenerator.UnityEditorTools.Tests
{
    /// <summary>交差点の設備と、途中の横断歩道の表示。</summary>
    public class EquipmentDisplayTests
    {
        private const string Residential = "residential";
        private const string ScenePath = "Assets/EquipmentDisplayTests.unity";
        private const string PrefabPath = "Assets/EquipmentDisplayTests.prefab";

        private RoadObjectSet _models;
        private RoadNetworkComponent _component;

        /// <summary>原点で直角に交わる、街の2車線（東西、1本目）と住宅街（南北、2本目）。</summary>
        [SetUp]
        public void SetUp()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            GameObject model = GameObject.CreatePrimitive(PrimitiveType.Cube);
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(model, PrefabPath);
            Object.DestroyImmediate(model);
            _models = ScriptableObject.CreateInstance<RoadObjectSet>();
            var fields = new SerializedObject(_models);
            fields.FindProperty("_stopSign").objectReferenceValue = prefab;
            fields.ApplyModifiedPropertiesWithoutUndo();

            RoadNetwork network = RoadTestScene.Network(RoadTestScene.City, new Vec3(-50, 0, 0), new Vec3(50, 0, 0));
            RoadTestScene.Add(network, Residential, new Vec3(0, 0, -50), new Vec3(0, 0, 50));
            _component = RoadTestScene.Show(network);
            _component.Objects = _models;
        }

        [TearDown]
        public void TearDown()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Object.DestroyImmediate(_models);
            AssetDatabase.DeleteAsset(ScenePath);
            AssetDatabase.DeleteAsset(PrefabPath);
        }

        [Test]
        public void StopSigns_FaceTheCarsThatEnter()
        {
            _component.transform.SetPositionAndRotation(new Vector3(5, 2, -8), Quaternion.Euler(0, 30, 0));
            IReadOnlyList<JunctionObject> placed = JunctionObjects.Place(Junction(), _component.Quality);
            Transform[] signs = Signs();

            Assert.That(signs, Has.Length.EqualTo(2));
            for (int i = 0; i < signs.Length; i++)
            {
                Vector3 position = _component.transform.TransformPoint(placed[i].Position.ToVector3());
                Vector3 facing = _component.transform.TransformDirection(
                    new Vector3((float)placed[i].Facing.X, 0, (float)placed[i].Facing.Z));
                Assert.That(Vector3.Distance(signs[i].position, position), Is.LessThan(1e-3f));
                Assert.That(Vector3.Dot(signs[i].forward, facing), Is.GreaterThan(0.9999f));
                Assert.That(signs[i].gameObject.hideFlags.HasFlag(HideFlags.DontSaveInEditor));
            }
        }

        [Test]
        public void SignStyle_ChoosesTheModel_AndIsUndone()
        {
            var fields = new SerializedObject(_models);
            fields.FindProperty("_stopSignEnglish").objectReferenceValue =
                AssetDatabase.LoadAssetAtPath<RoadObjectSet>(
                    "Packages/com.eyunya11.roadgenerator/Runtime/Unity/Standard/RoadObjectSet.asset")
                    .For(RoadObjectKind.StreetLight);
            fields.ApplyModifiedPropertiesWithoutUndo();
            Editor editor = Editor.CreateEditor(_component);
            try
            {
                var field = editor.CreateInspectorGUI().Q<PopupField<StopSignStyle>>("StopSigns");
                Assert.That(field.text, Is.EqualTo("2種類を混ぜる"));

                RoadNetworkComponentEditor.SetStopSigns(_component, StopSignStyle.English);
                Assert.That(Signs("StopSignEnglish"), Has.Length.EqualTo(2));
                Assert.That(Signs("StopSignEnglish")[0].GetComponentInChildren<LODGroup>(), Is.Not.Null);
                Undo.IncrementCurrentGroup();
                RoadNetworkComponentEditor.SetStopSigns(_component, StopSignStyle.Japanese);
                Assert.That(Signs("StopSignEnglish"), Is.Empty);
                Assert.That(Signs("StopSign"), Has.Length.EqualTo(2));
                Undo.PerformUndo();
                Assert.That(_component.StopSigns, Is.EqualTo(StopSignStyle.English));
            }
            finally
            {
                Object.DestroyImmediate(editor);
            }
        }

        [TestCase(StopSignStyle.Japanese)]
        [TestCase(StopSignStyle.English)]
        public void WithOnlyOneModel_ItIsUsedForBoth(StopSignStyle style)
        {
            _component.StopSigns = style;
            Assert.That(Signs(), Has.Length.EqualTo(2));
        }

        [Test]
        public void WithoutAModelOrObjects_NothingIsPlaced()
        {
            _component.Objects = null;
            Assert.That(Signs(), Is.Empty);
            var empty = ScriptableObject.CreateInstance<RoadObjectSet>();
            _component.Objects = empty;
            Assert.That(Signs(), Is.Empty);

            _component.Objects = _models;
            Assert.That(Signs(), Has.Length.EqualTo(2));
            _component.Quality = new MeshQuality { Objects = false };
            Assert.That(Signs(), Is.Empty);
            Object.DestroyImmediate(empty);
        }

        [TestCase(true, true, true)]
        [TestCase(true, false, true)]
        [TestCase(false, false, false)]
        public void Signs_AreHitWhenAnyRoadIs(bool first, bool second, bool expected)
        {
            _component.Network.Roads[0].HasCollider = first;
            _component.Network.Roads[1].HasCollider = second;
            _component.RebuildAll();

            Assert.That(
                Signs().SelectMany(sign => sign.GetComponentsInChildren<Collider>()).Select(part => part.enabled),
                Is.All.EqualTo(expected));
        }

        [UnityTest]
        public IEnumerator ChangingTheControl_RemovesSignsAndLines_AndUndoPutsThemBack()
        {
            float before = WhiteArea(RoadTestScene.Junctions(_component).Single());
            Undo.IncrementCurrentGroup();
            Undo.RecordObject(_component, "種類を変える");
            _component.Edit(editor => editor.SetJunctionControl(Junction().Id, JunctionControl.None));
            Undo.FlushUndoRecordObjects();
            Assert.That(Signs(), Is.Empty);
            Assert.That(WhiteArea(RoadTestScene.Junctions(_component).Single()), Is.LessThan(before - 1));

            Undo.PerformUndo();
            yield return null;
            Assert.That(Signs(), Has.Length.EqualTo(2));
            Assert.That(WhiteArea(RoadTestScene.Junctions(_component).Single()), Is.EqualTo(before).Within(1e-3f));
        }

        [Test]
        public void EditingAMouth_KeepsOtherJunctions()
        {
            RoadTestScene.Add(_component.Network, RoadTestScene.City, new Vec3(200, 0, -50), new Vec3(200, 0, 50));
            RoadTestScene.Add(_component.Network, RoadTestScene.City, new Vec3(150, 0, 0), new Vec3(250, 0, 0));
            _component.RebuildAll();
            Junction edited = Find().Single(junction => junction.Position.X > 100);
            Transform kept = RoadTestScene.Junctions(_component).Single(view => view.localPosition.x < 100);
            Transform old = RoadTestScene.Junctions(_component).Single(view => view.localPosition.x > 100);
            float before = WhiteArea(old);

            JunctionMouth mouth = edited.Mouths[0];
            _component.Edit(editor => editor.SetMouths(new[]
            {
                (mouth.PlaceId, new MouthEdit
                {
                    RoadId = mouth.RoadId, LeavesForward = mouth.LeavesForward, Crosswalk = EquipmentChoice.Off,
                }),
            }));

            Assert.That(kept != null, "関係ない交差点を作り直した");
            Assert.That(old == null);
            Assert.That(RoadTestScene.Junctions(_component), Has.Length.EqualTo(2));
            Assert.That(
                WhiteArea(RoadTestScene.Junctions(_component).Single(view => view.localPosition.x > 100)),
                Is.LessThan(before - 5));
        }

        [Test]
        public void AddingACrosswalk_RebuildsOnlyThatRoad()
        {
            RoadNetwork network = _component.Network;
            RoadTestScene.Add(network, RoadTestScene.City, new Vec3(0, 0, 200), new Vec3(100, 0, 200));
            _component.RebuildAll();
            Transform[] roads = network.Roads.Select(road => RoadTestScene.Road(_component, road.Id)).ToArray();
            Transform junction = RoadTestScene.Junctions(_component).Single();
            float before = WhiteArea(roads[2]);

            Assert.That(_component.Edit(editor => editor.AddCrosswalk(network.Roads[2].Id, 50)).Success);
            Assert.That(roads[0] != null && roads[1] != null && junction != null);
            Assert.That(roads[2] == null);
            Assert.That(
                WhiteArea(RoadTestScene.Road(_component, network.Roads[2].Id)), Is.GreaterThan(before + 5));
        }

        [Test]
        public void ChangingTheType_DecidesAgain_ButKeepsTheEditedMouth()
        {
            RoadNetwork network = _component.Network;
            _component.Edit(editor => editor.SetType(network.Roads[1].Id, RoadTestScene.City));
            Assert.That(Junction().Control, Is.EqualTo(JunctionControl.Signal));
            Assert.That(Signs(), Is.Empty);
            JunctionMouth mouth = Junction().Mouths.First(item => item.RoadId == network.Roads[1].Id);
            _component.Edit(editor => editor.SetMouths(new[]
            {
                (mouth.PlaceId, new MouthEdit
                {
                    RoadId = mouth.RoadId, LeavesForward = mouth.LeavesForward, StopLine = EquipmentChoice.Off,
                }),
            }));

            _component.Edit(editor => editor.SetType(network.Roads[1].Id, Residential));
            Assert.That(Junction().Control, Is.EqualTo(JunctionControl.Stop));
            Assert.That(
                Junction().Mouths.Where(item => item.RoadId == network.Roads[1].Id)
                    .Select(item => (item.LeavesForward, item.Layout.Equipment.HasStopLine)),
                Is.EquivalentTo(new[] { (mouth.LeavesForward, false), (!mouth.LeavesForward, true) }));
            Assert.That(Signs(), Has.Length.EqualTo(2));
        }

        [Test]
        public void Preview_ShowsTheLines_AndLeavesTheData()
        {
            RoadNetwork single = RoadTestScene.Network(RoadTestScene.City, new Vec3(-50, 0, 0), new Vec3(50, 0, 0));
            _component.Network = single;
            string before = JsonUtility.ToJson(_component);
            RoadNetwork edited = single.Clone();
            var editor = new RoadNetworkEditor(edited, _component.TypeSource);
            editor.AddRoad(RoadTestScene.City, new[] { new Vec3(0, 0, -50), new Vec3(0, 0, 50) });
            _component.ShowPreview(edited, editor.ChangedRoadIds);

            // 横断歩道4つと停止線4つ。中央線などを足すと、これより多い。
            Assert.That(WhiteArea(RoadTestScene.Junctions(_component).Single()), Is.GreaterThan(40));
            Assert.That(JsonUtility.ToJson(_component), Is.EqualTo(before));
        }

        [Test]
        public void OldData_ShowsTheEquipment_WithoutBeingChanged()
        {
            _component.Network.Version = 4;
            EditorSceneManager.SaveScene(SceneManager.GetActiveScene(), ScenePath);
            EditorSceneManager.OpenScene(ScenePath);
            _component = Object.FindFirstObjectByType<RoadNetworkComponent>();
            _component.SendMessage("Update");

            Assert.That(WhiteArea(RoadTestScene.Junctions(_component).Single()), Is.GreaterThan(1.5f));
            Assert.That(_component.Network.Version, Is.EqualTo(4));
            Assert.That(SceneManager.GetActiveScene().isDirty, Is.False);
        }

        [Test]
        public void Walking_CrossesKerbsOfTwoCentimetres()
        {
            RoadNetwork network = RoadTestScene.Network(RoadTestScene.City, new Vec3(-50, 0, 0), new Vec3(50, 0, 0));
            RoadTestScene.Add(network, RoadTestScene.City, new Vec3(0, 0, -50), new Vec3(0, 0, 50));
            _component.Network = network;
            JunctionMouth mouth = Junction().Mouths.Single(item => item.RoadId == network.Roads[0].Id && item.LeavesForward);
            Physics.SyncTransforms();
            float middle = (float)(mouth.Layout.CrosswalkStartAt(0) + mouth.Layout.CrosswalkWidth / 2) - 50;
            float across = (float)mouth.Distance - 50;

            // 横断歩道を、片方の歩道から反対の歩道まで歩く。
            AssertSteps(0.021f, Range(-5, 5, 0.01f).Select(z => new Vector2(middle, z)));

            // 口の境目を、車道でも歩道でも、段差なく通る。
            for (float z = -5.25f; z <= 5.25f; z += 0.5f)
            {
                AssertSteps(0.005f, Range(across - 0.1f, across + 0.1f, 0.01f).Select(x => new Vector2(x, z)));
            }

            static IEnumerable<float> Range(float from, float to, float step) =>
                Enumerable.Range(0, Mathf.RoundToInt((to - from) / step) + 1).Select(i => from + i * step);

            static void AssertSteps(float limit, IEnumerable<Vector2> path)
            {
                float? before = null;
                foreach (Vector2 at in path)
                {
                    Assert.That(
                        Physics.Raycast(new Vector3(at.x, 50, at.y), Vector3.down, out RaycastHit hit), $"穴: {at}");
                    Assert.That(
                        Math.Abs(hit.point.y - (before ?? hit.point.y)), Is.LessThanOrEqualTo(limit), $"段差: {at}");
                    before = hit.point.y;
                }
            }
        }

        private Junction Junction() => Find().Single();

        private IReadOnlyList<Junction> Find() =>
            JunctionFinder.Find(_component.Index, _component.Network.Roads.Select(road => road.Id));

        private Transform[] Signs() => Signs("StopSign").Concat(Signs("StopSignEnglish")).ToArray();

        private Transform[] Signs(string kind) => _component.GetComponentsInChildren<Transform>(true)
            .Where(part => part.name == kind).ToArray();

        /// <summary>いちばん細かい形の、白い線の面積（m²）。</summary>
        private static float WhiteArea(Transform view)
        {
            Material white = RoadTestScene.Materials.For(SurfaceKind.WhiteLine);
            float area = 0;
            foreach (MeshRenderer part in view.GetComponentsInChildren<MeshRenderer>(true).Where(part => part.name == "粗さ 0"))
            {
                Mesh mesh = part.GetComponent<MeshFilter>().sharedMesh;
                Vector3[] vertices = mesh.vertices;
                for (int i = 0; i < mesh.subMeshCount; i++)
                {
                    if (part.sharedMaterials[i] != white)
                    {
                        continue;
                    }

                    int[] triangles = mesh.GetTriangles(i);
                    for (int k = 0; k < triangles.Length; k += 3)
                    {
                        Vector3 origin = vertices[triangles[k]];
                        area += Vector3.Cross(
                            vertices[triangles[k + 1]] - origin, vertices[triangles[k + 2]] - origin).magnitude / 2;
                    }
                }
            }

            return area;
        }
    }
}
