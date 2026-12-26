using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using RoadGenerator.Core;
using RoadGenerator.UnityRuntime;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;

namespace RoadGenerator.UnityEditorTools.Tests
{
    // 再生を始めると、テストの変数は読み込み直しで消える。SetUp ももう一度呼ばれるので、使わない。
    // 途中で再生を始めるテストの中では、ラムダ式から、そのテストの変数を使えない。
    public class RoadNetworkPlayModeTests
    {
        private static RoadNetworkComponent Component => Object.FindFirstObjectByType<RoadNetworkComponent>();

        [UnityTest]
        public IEnumerator PlayMode_ShowsAndEditsTheRoads()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RoadTestScene.Show(RoadTestScene.TwoRoads());
            yield return new EnterPlayMode();
            Assert.That(Application.isPlaying, Is.True);
            Assert.That(RoadTestScene.Roads(Component), Has.Length.EqualTo(2));

            Component.AddRoad(RoadTestScene.City, new[] { new Vector3(0, 0, 200), new Vector3(50, 0, 200) });
            MoveFirstRoad(Component);
            yield return null;
            Assert.That(RoadTestScene.Roads(Component), Has.Length.EqualTo(3));

            // 消した道路は、同じフレームでも当たらない。
            Component.Edit(editor => editor.RemoveRoad(Component.Network.Roads[1].Id));
            Physics.SyncTransforms();
            Assert.That(Physics.Raycast(new Vector3(40, 50, 100), Vector3.down), Is.False);

            Component.gameObject.SetActive(false);
            yield return null;
            Assert.That(RoadTestScene.MeshCount, Is.Zero);

            yield return new ExitPlayMode();
            Assert.That(RoadTestScene.Roads(Component), Has.Length.EqualTo(2));
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        }

        [UnityTest]
        public IEnumerator CrossingRoadInPlayMode_MakesAJunction()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RoadTestScene.Show(RoadTestScene.TwoRoads());
            yield return new EnterPlayMode();
            Component.AddRoad(RoadTestScene.City, new[] { new Vector3(20, 0, -50), new Vector3(20, 0, 50) });
            Component.AddRoad(RoadTestScene.City, new[] { new Vector3(60, 0, -50), new Vector3(60, 0, 50) });
            Assert.That(VisibleJunctions(), Is.EqualTo(2));
            Component.Edit(editor => editor.RemoveRoad(Component.Network.Roads[3].Id));
            Assert.That(VisibleJunctions(), Is.EqualTo(1));
            Physics.SyncTransforms();
            Assert.That(Physics.Raycast(new Vector3(20, 50, 0), Vector3.down), Is.True);

            yield return new ExitPlayMode();
            Assert.That(RoadTestScene.Junctions(Component), Is.Empty);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        }

        [UnityTest]
        public IEnumerator PausedPlayMode_ShowsOnlyTheLastPreview()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RoadTestScene.Show(RoadTestScene.TwoRoads());
            yield return new EnterPlayMode();
            EditorApplication.isPaused = true;
            for (int i = 0; i < 30; i++)
            {
                PreviewFirstRoad(Component, 90 + i);
                Assert.That(VisibleRoads(), Is.EqualTo(2));
                yield return null;
            }

            Component.EndPreview();
            Assert.That(VisibleRoads(), Is.EqualTo(2));
            MoveFirstRoad(Component);
            Assert.That(VisibleRoads(), Is.EqualTo(2));

            EditorApplication.isPaused = false;
            yield return new ExitPlayMode();
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        }

        [UnityTest]
        public IEnumerator Signals_FollowTheGivenTime()
        {
            ShowSignals();
            yield return new EnterPlayMode();
            RoadSignals signals = Component.Signals;
            int id = signals.JunctionIds.Single();
            double cycle = PlanOf(id).Cycle;
            var seen = new HashSet<string>();
            for (double second = 0; second < cycle; second += 0.75)
            {
                signals.SetTimeOfDay(36000 + second);
                yield return null;
                seen.Add(AssertLit(id));
            }

            // 青、黄、赤と、歩行者の点滅。
            Assert.That(seen.Count, Is.GreaterThanOrEqualTo(7));
            signals.SetTimeOfDay(43200);
            yield return null;
            Assert.That(signals.Seconds, Is.EqualTo(43200), "渡した時刻のほかでは進まない");

            // 夜の点滅は、0.5秒ごとに替わる。
            ChangeSignal(new SignalEdit { Night = EquipmentChoice.On });
            signals.SetTimeOfDay(7200.25);
            yield return null;
            string on = AssertLit(id);
            Assert.That(signals.CarAt(id, 0), Is.EqualTo(SignalLight.FlashingYellow).Or.EqualTo(SignalLight.FlashingRed));
            signals.SetTimeOfDay(7200.75);
            yield return null;
            Assert.That(AssertLit(id), Is.Not.EqualTo(on));
            Assert.That(Heads(false).Select(SignalTestModels.LitOf), Is.All.EqualTo(-1));
            yield return new ExitPlayMode();
            Clean();
        }

        [UnityTest]
        public IEnumerator Signals_AdvanceByThemselves_AndStopWithTheTimeScale()
        {
            ShowSignals();
            yield return new EnterPlayMode();
            RoadSignals signals = Component.Signals;
            double start = signals.Seconds;
            yield return null;
            yield return null;
            Assert.That(signals.Seconds, Is.GreaterThan(start));
            Time.timeScale = 0;
            yield return null;
            start = signals.Seconds;
            yield return null;
            yield return null;
            Assert.That(signals.Seconds, Is.EqualTo(start));
            Time.timeScale = 1;
            yield return new ExitPlayMode();
            Clean();
        }

        [UnityTest]
        public IEnumerator EditingInPlayMode_KeepsTheLights()
        {
            ShowSignals();
            yield return new EnterPlayMode();
            RoadSignals signals = Component.Signals;
            int id = signals.JunctionIds.Single();

            // 東西の道路でないほうを青にする。編集画面の初めの色とは違う。
            Assert.That(signals.HoldGreen(id, PlanOf(id).Phases[1].Mouths[0]));
            yield return null;
            string held = AssertLit(id);
            SignalHead first = Heads(false)[0];

            Component.AddRoad(RoadTestScene.City, new[] { new Vector3(0, 0, 300), new Vector3(50, 0, 300) });
            Assert.That(first != null, "離れた道路を足しただけで、作り直した");
            Assert.That(AssertLit(id), Is.EqualTo(held));

            // 作り直しても、同じフレームのうちに今の色になる。
            ChangeSignal(new SignalEdit { Style = SignalStyle.Vertical });
            Assert.That(Component.Signals, Is.SameAs(signals));
            Assert.That(AssertLit(id), Is.EqualTo(held));
            Component.RebuildAll();
            Assert.That(AssertLit(id), Is.EqualTo(held));
            yield return null;
            Assert.That(AssertLit(id), Is.EqualTo(held));

            RoadNetworkComponent component = Component;
            component.gameObject.SetActive(false);
            yield return null;
            component.gameObject.SetActive(true);
            Assert.That(AssertLit(id), Is.EqualTo(held));
            yield return new ExitPlayMode();
            Clean();
        }

        [UnityTest]
        public IEnumerator PressingTheButton_StopsTheCars()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RoadTestScene.Show(RoadTestScene.TwoRoads()).Objects = SignalTestModels.Create();
            Component.Edit(editor => editor.AddCrosswalk(Component.Network.Roads[0].Id, 40));
            Component.Edit(editor => editor.SetCrosswalkButton(Component.Network.Crosswalks[0].Id, true));
            yield return new EnterPlayMode();
            RoadSignals signals = Component.Signals;
            int id = signals.ButtonIds.Single();
            double start = signals.Seconds;
            Assert.That(signals.Press(id));
            var seen = new List<int>();
            for (double second = 0; second < 90; second++)
            {
                signals.SetTimeOfDay(start + second);
                yield return null;
                int[] cars = Heads(false).Select(SignalTestModels.LitOf).Distinct().ToArray();
                Assert.That(cars, Is.EqualTo(new[] { IndexOf(signals.CarAtCrosswalk(id)) }));
                Assert.That(
                    Heads(true).Select(SignalTestModels.LitOf),
                    Is.All.EqualTo(Expected(signals.WalkAtCrosswalk(id), signals.Seconds)));
                if (seen.Count == 0 || seen[seen.Count - 1] != cars[0])
                {
                    seen.Add(cars[0]);
                }
            }

            Assert.That(seen, Is.EqualTo(new[] { 0, 1, 2, 0 }));
            yield return new ExitPlayMode();
            Clean();
        }

        [UnityTest]
        public IEnumerator HundredSignals_AreFast()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RoadNetwork network = RoadTestScene.Network(RoadTestScene.City, new Vec3(-50, 0, 0), new Vec3(950, 0, 0));
            for (int i = 0; i < 10; i++)
            {
                RoadTestScene.Add(network, RoadTestScene.City, new Vec3(i * 100, 0, -50), new Vec3(i * 100, 0, 950));
                if (i > 0)
                {
                    RoadTestScene.Add(network, RoadTestScene.City, new Vec3(-50, 0, i * 100), new Vec3(950, 0, i * 100));
                }
            }

            RoadNetworkComponent shown = RoadTestScene.Show(network);
            shown.Quality = MeshQuality.Simple;
            shown.Quality.Objects = true;
            shown.HasColliders = false;
            shown.Objects = SignalTestModels.Create();
            yield return new EnterPlayMode();
            RoadSignals signals = Component.Signals;
            Assert.That(signals.JunctionIds, Has.Length.EqualTo(100));
            RoadNetworkComponent component = Component;
            var times = new List<double>();
            for (int i = 0; i < 400; i++)
            {
                signals.SetTimeOfDay(43200 + i * 0.25);
                var watch = System.Diagnostics.Stopwatch.StartNew();
                component.SendMessage("Update");
                times.Add(watch.Elapsed.TotalMilliseconds);
            }

            times.Sort();
            TestContext.WriteLine($"信号100か所の1フレーム: 中央値 {times[200]:F3} ms、最大 {times[399]:F3} ms");
            Assert.That(times[200], Is.LessThan(2));
            yield return new ExitPlayMode();
            Clean();
        }

        /// <summary>原点で直角に交わる、街の2車線の2本。</summary>
        private static void ShowSignals()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RoadNetwork network = RoadTestScene.Network(RoadTestScene.City, new Vec3(-50, 0, 0), new Vec3(50, 0, 0));
            RoadTestScene.Add(network, RoadTestScene.City, new Vec3(0, 0, -50), new Vec3(0, 0, 50));
            RoadTestScene.Show(network).Objects = SignalTestModels.Create();
        }

        /// <summary>1つだけある交差点の信号を変える。</summary>
        private static void ChangeSignal(SignalEdit signal) => Component.Edit(
            editor => editor.SetSignal(Component.Signals.JunctionIds.Single(), signal));

        private static SignalPlan PlanOf(int id) => SignalPlan.Create(Component.Index.JunctionAt(id));

        private static void Clean()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            SignalTestModels.Delete();
        }

        /// <summary>消したあとで、フレームの終わりまで残っているものを除く。</summary>
        private static SignalHead[] Heads(bool isWalk) => SignalTestModels.HeadsOf(Component, isWalk)
            .Where(head => head.gameObject.activeInHierarchy).ToArray();

        /// <summary>交差点の灯器が、どれも <see cref="RoadNetworkComponent.Signals"/> のとおりか。</summary>
        /// <returns>灯りの並び。</returns>
        private static string AssertLit(int id)
        {
            RoadSignals signals = Component.Signals;
            JunctionObject[] placed = JunctionObjects.Place(
                Component.Index.JunctionAt(id), Component.Quality).Where(item => item.Mouth >= 0).ToArray();
            int[] cars = placed.Where(item => !item.Kind.ToString().EndsWith("WalkSignal")).Select(item => item.Mouth)
                .Select(mouth => Expected(signals.CarAt(id, mouth), signals.Seconds)).ToArray();
            int[] walks = placed.Where(item => item.Kind.ToString().EndsWith("WalkSignal")).Select(item => item.Mouth)
                .Select(mouth => Expected(signals.WalkAt(id, mouth), signals.Seconds)).ToArray();
            Assert.That(cars, Has.Length.EqualTo(4));
            Assert.That(Heads(false).Select(SignalTestModels.LitOf), Is.EqualTo(cars));
            Assert.That(Heads(true).Select(SignalTestModels.LitOf), Is.EqualTo(walks));
            return string.Join(",", cars.Concat(walks));
        }

        private static int Expected(SignalLight light, double seconds) =>
            RoadSignals.IsLit(light, seconds) ? IndexOf(light) : -1;

        private static int IndexOf(SignalLight light) => light switch
        {
            SignalLight.Green or SignalLight.FlashingGreen => 0,
            SignalLight.Yellow or SignalLight.FlashingYellow => 1,
            _ => 2,
        };

        private static int VisibleRoads() =>
            RoadTestScene.Roads(Component).Count(road => road.gameObject.activeSelf);

        private static int VisibleJunctions() =>
            RoadTestScene.Junctions(Component).Count(junction => junction.gameObject.activeSelf);

        private static void PreviewFirstRoad(RoadNetworkComponent component, double x)
        {
            RoadNetwork edited = component.Network.Clone();
            var editor = new RoadNetworkEditor(edited, component.TypeSource);
            editor.MoveNode(edited.Roads[0].EndNodeId, new Vec3(x, 0, 0));
            component.ShowPreview(edited, editor.ChangedRoadIds);
        }

        private static void MoveFirstRoad(RoadNetworkComponent component) =>
            component.Edit(editor => editor.MoveNode(component.Network.Roads[0].EndNodeId, new Vec3(80, 0, 10)));
    }
}
