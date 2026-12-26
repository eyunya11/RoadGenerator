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
using Object = UnityEngine.Object;

namespace RoadGenerator.UnityEditorTools.Tests
{
    /// <summary>信号機の表示。編集画面では、番の1つ目を青にして見せる。</summary>
    public class SignalDisplayTests
    {
        private const string ScenePath = "Assets/SignalDisplayTests.unity";

        private RoadNetworkComponent _component;

        /// <summary>原点で直角に交わる、街の2車線（東西、1本目）と（南北、2本目）。</summary>
        [SetUp]
        public void SetUp()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RoadNetwork network = RoadTestScene.Network(RoadTestScene.City, new Vec3(-50, 0, 0), new Vec3(50, 0, 0));
            RoadTestScene.Add(network, RoadTestScene.City, new Vec3(0, 0, -50), new Vec3(0, 0, 50));
            _component = RoadTestScene.Show(network);
            _component.Objects = SignalTestModels.Create();
        }

        [TearDown]
        public void TearDown()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            SignalTestModels.Delete();
            AssetDatabase.DeleteAsset(ScenePath);
        }

        [Test]
        public void CityCross_ShowsTheFirstPhase()
        {
            Assert.That(Named("TallPost"), Has.Length.EqualTo(4));
            Assert.That(Named("ShortPost"), Has.Length.EqualTo(4));
            AssertFirstPhase(RoadTestScene.Junctions(_component).Single(), Find().Single());
            Assert.That(Cars().Select(SignalTestModels.LitOf), Is.EquivalentTo(new[] { 0, 0, 2, 2 }));
            Assert.That(Walks().Select(SignalTestModels.LitOf), Is.EquivalentTo(new[] { 0, 0, 0, 0, 2, 2, 2, 2 }));
        }

        [Test]
        public void SameLight_IsLeftAlone_AndTheAssetIsNotChanged()
        {
            SignalHead head = Cars()[0];
            var renderer = head.GetComponent<Renderer>();
            head.Show(SignalLight.Yellow, true);
            Assert.That(SignalTestModels.LitOf(head), Is.EqualTo(1));
            Material[] mark = Enumerable.Repeat(renderer.sharedMaterials[4], 5).ToArray();
            renderer.sharedMaterials = mark;
            head.Show(SignalLight.FlashingYellow, true);
            Assert.That(renderer.sharedMaterials, Is.EqualTo(mark), "同じ灯りなのに、材質を替えた");
            head.Show(SignalLight.FlashingYellow, false);
            Assert.That(SignalTestModels.LitOf(head), Is.EqualTo(-1));
            head.Show(SignalLight.FlashingRed, true);
            Assert.That(SignalTestModels.LitOf(head), Is.EqualTo(2));
            head.Show(SignalLight.Off, true);
            Assert.That(SignalTestModels.LitOf(head), Is.EqualTo(-1));

            Assert.That(
                SignalTestModels.LitOf(_component.Objects.For(JunctionObjectKind.CarSignal).GetComponent<SignalHead>()),
                Is.EqualTo(-1), "元のモデルが変わった");
        }

        [Test]
        public void WithoutModels_NothingBreaks()
        {
            var empty = ScriptableObject.CreateInstance<RoadObjectSet>();
            _component.Objects = empty;
            Assert.That(Heads(), Is.Empty);
            Assert.That(_component.Signals.CarAt(Find().Single().Id, 0), Is.Not.EqualTo(SignalLight.Off));

            // 灯りの部品が付いていないモデル。
            GameObject plain = SignalTestModels.Create().For(JunctionObjectKind.PushButton);
            var fields = new SerializedObject(empty);
            fields.FindProperty("_carSignal").objectReferenceValue = plain;
            fields.ApplyModifiedPropertiesWithoutUndo();
            _component.RebuildAll();
            Assert.That(Named("CarSignal").Length + Named("OldCarSignal").Length, Is.EqualTo(4));
            Object.DestroyImmediate(empty);
        }

        [TestCase(JunctionObjectKind.OldCarSignalVertical, "_oldCarSignalVertical", "_carSignalVertical")]
        [TestCase(JunctionObjectKind.OldCarSignalVertical, "_carSignalVertical", "_oldCarSignal", "_carSignal")]
        [TestCase(JunctionObjectKind.OldCarSignalVertical, "_oldCarSignal", "_carSignal")]
        [TestCase(JunctionObjectKind.CarSignal, "_oldCarSignal", "_carSignalVertical")]
        [TestCase(JunctionObjectKind.CarSignal, "_carSignalVertical", "_oldCarSignalVertical")]
        [TestCase(JunctionObjectKind.CarSignalVertical, "_oldCarSignalVertical", "_carSignal")]
        [TestCase(JunctionObjectKind.OldWalkSignal, "_walkSignal", "_carSignal")]
        [TestCase(JunctionObjectKind.WalkSignal, "_oldWalkSignal")]
        public void EmptyModel_IsReplacedByANearOne(JunctionObjectKind kind, string expected, params string[] others)
        {
            RoadObjectSet set = SignalTestModels.Create(others.Prepend(expected).ToArray());
            Assert.That(set.For(kind).name, Is.EqualTo(expected));
        }

        [UnityTest]
        public IEnumerator ChangingSeconds_KeepsTheJunction()
        {
            Transform shown = RoadTestScene.Junctions(_component).Single();
            Transform[] roads = RoadTestScene.Roads(_component);
            int place = Find().Single().Id;
            RoadSignals signals = _component.Signals;
            Undo.IncrementCurrentGroup();
            Undo.RecordObject(_component, "秒数を変える");
            Assert.That(_component.Edit(editor => editor.SetSignal(place, new SignalEdit { MainGreen = 77 })).Success);
            Undo.FlushUndoRecordObjects();

            Assert.That(shown != null && roads.All(road => road != null), "作り直した");
            Assert.That(_component.Signals, Is.SameAs(signals));
            Assert.That(SecondsOfGreen(place), Is.EqualTo(77));

            Undo.PerformUndo();
            yield return null;
            Assert.That(SecondsOfGreen(place), Is.Not.EqualTo(77));
            Assert.That(shown != null && roads.All(road => road != null), "元に戻すときに作り直した");
        }

        [Test]
        public void ChangingTheStyle_RebuildsOnlyThatJunction()
        {
            Transform far = AddFarCross();
            Transform near = RoadTestScene.Junctions(_component).Single(view => view.localPosition.x < 100);
            int place = Find().Single(junction => junction.Position.X < 100).Id;
            _component.Edit(editor => editor.SetSignal(
                place, new SignalEdit { Style = SignalStyle.Vertical, Age = SignalAge.Old }));

            Assert.That(far != null && near == null);
            Assert.That(Named("OldCarSignalVertical"), Has.Length.EqualTo(4));
        }

        [UnityTest]
        public IEnumerator SignalAges_AreUsedUnlessTheJunctionDecides()
        {
            AddFarCross();
            _component.Edit(editor => editor.SetSignal(
                Find().Single(junction => junction.Position.X > 100).Id, new SignalEdit { Age = SignalAge.Old }));
            string before = Names();
            Undo.IncrementCurrentGroup();
            Undo.RecordObject(_component, "新旧を変える");
            _component.SignalAges = SignalAge.New;
            Undo.FlushUndoRecordObjects();
            Assert.That(Named("CarSignal"), Has.Length.EqualTo(4));
            Assert.That(Named("OldCarSignal"), Has.Length.EqualTo(4));

            Undo.PerformUndo();
            yield return null;
            Assert.That(_component.SignalAges, Is.EqualTo(SignalAge.Auto));
            Assert.That(Names(), Is.EqualTo(before));
            _component.SignalAges = SignalAge.Old;
            Assert.That(Named("OldCarSignal"), Has.Length.EqualTo(8));

            string Names() => string.Join(",", Heads().Select(head => head.name));
        }

        [Test]
        public void PushButton_RebuildsOnlyThatRoad()
        {
            RoadNetwork network = _component.Network;
            RoadTestScene.Add(network, RoadTestScene.City, new Vec3(0, 0, 200), new Vec3(100, 0, 200));
            _component.RebuildAll();
            int road = network.Roads[2].Id;
            _component.Edit(editor => editor.AddCrosswalk(road, 50));
            Transform junction = RoadTestScene.Junctions(_component).Single();
            Transform old = RoadTestScene.Road(_component, road);
            Assert.That(old.GetComponentsInChildren<SignalHead>(true), Is.Empty);

            _component.Edit(editor => editor.SetCrosswalkButton(network.Crosswalks[0].Id, true));
            Transform shown = RoadTestScene.Road(_component, road);
            Assert.That(junction != null && old == null);
            Assert.That(
                SignalTestModels.HeadsOf(shown, false).Select(SignalTestModels.LitOf), Is.EqualTo(new[] { 0, 0 }));
            Assert.That(
                SignalTestModels.HeadsOf(shown, true).Select(SignalTestModels.LitOf), Is.EqualTo(new[] { 2, 2 }));
            Transform[] buttons = shown.GetComponentsInChildren<Transform>(true)
                .Where(part => part.name == "PushButton").ToArray();
            Assert.That(buttons, Has.Length.EqualTo(2));
            Assert.That(
                buttons.Select(button => button.position.z), Is.All.InRange(195.8f, 204.2f).And.All.Not.InRange(196f, 204f));
        }

        [Test]
        public void Preview_ShowsTheFirstPhase_AndLeavesTheData()
        {
            string before = JsonUtility.ToJson(_component);
            RoadNetwork edited = _component.Network.Clone();
            var editor = new RoadNetworkEditor(edited, _component.TypeSource);
            editor.AddRoad(RoadTestScene.City, new[] { new Vec3(30, 0, -50), new Vec3(30, 0, 50) });
            _component.ShowPreview(edited, editor.ChangedRoadIds);
            Transform[] shown = RoadTestScene.Junctions(_component).Where(view => view.gameObject.activeSelf).ToArray();

            Assert.That(shown, Has.Length.EqualTo(2));
            foreach (Transform view in shown)
            {
                Assert.That(
                    SignalTestModels.HeadsOf(view, false).Select(SignalTestModels.LitOf), Is.EquivalentTo(new[] { 0, 0, 2, 2 }));
            }

            Assert.That(JsonUtility.ToJson(_component), Is.EqualTo(before));
        }

        [Test]
        public void Heads_AreNotSaved()
        {
            int count = Heads().Length;
            EditorSceneManager.SaveScene(SceneManager.GetActiveScene(), ScenePath);
            Assert.That(System.IO.File.ReadAllText(ScenePath), Does.Not.Contain("CarSignal"));
            _component.enabled = false;
            Assert.That(Heads(), Is.Empty);
            _component.enabled = true;
            Assert.That(Heads(), Has.Length.EqualTo(count));
        }

        private Transform AddFarCross()
        {
            RoadTestScene.Add(_component.Network, RoadTestScene.City, new Vec3(200, 0, -50), new Vec3(200, 0, 50));
            RoadTestScene.Add(_component.Network, RoadTestScene.City, new Vec3(150, 0, 0), new Vec3(250, 0, 0));
            _component.RebuildAll();
            return RoadTestScene.Junctions(_component).Single(view => view.localPosition.x > 100);
        }

        /// <summary>主の道路が青になっている秒数。</summary>
        private double SecondsOfGreen(int place) => SignalPlan.Create(_component.Index.JunctionAt(place)).Phases[0].Green;

        private void AssertFirstPhase(Transform view, Junction junction)
        {
            SignalPhase first = SignalPlan.Create(junction).Phases[0];
            JunctionObject[] placed = JunctionObjects.Place(junction, _component.Quality)
                .Where(item => item.Mouth >= 0).ToArray();
            SignalHead[] heads = view.GetComponentsInChildren<SignalHead>(true);
            Assert.That(heads.Select(head => head.name), Is.EqualTo(placed.Select(item => item.Kind.ToString())));
            for (int i = 0; i < heads.Length; i++)
            {
                IReadOnlyList<int> green = heads[i].name.EndsWith("WalkSignal") ? first.Crosswalks : first.Mouths;
                Assert.That(SignalTestModels.LitOf(heads[i]), Is.EqualTo(green.Contains(placed[i].Mouth) ? 0 : 2));
                Assert.That(
                    Vector3.Distance(heads[i].transform.position, placed[i].Position.ToVector3()), Is.LessThan(1e-3f));
                var facing = new Vector3((float)placed[i].Facing.X, 0, (float)placed[i].Facing.Z);
                Assert.That(Vector3.Dot(heads[i].transform.forward, facing), Is.GreaterThan(0.9999f));
            }
        }

        private IReadOnlyList<Junction> Find() =>
            JunctionFinder.Find(_component.Index, _component.Network.Roads.Select(road => road.Id));

        private SignalHead[] Heads() => _component.GetComponentsInChildren<SignalHead>(true);

        private SignalHead[] Cars() => SignalTestModels.HeadsOf(_component, false);

        private SignalHead[] Walks() => SignalTestModels.HeadsOf(_component, true);

        private Transform[] Named(string kind) => _component.GetComponentsInChildren<Transform>(true)
            .Where(part => part.name == kind).ToArray();
    }
}
