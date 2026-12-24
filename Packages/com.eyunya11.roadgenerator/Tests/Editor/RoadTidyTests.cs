using System;
using System.Diagnostics;
using System.Linq;
using NUnit.Framework;
using RoadGenerator.Core;
using RoadGenerator.UnityRuntime;
using UnityEditor;
using UnityEditor.EditorTools;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace RoadGenerator.UnityEditorTools.Tests
{
    public class RoadTidyTests : RoadEditingFixture
    {
        private static RoadTidier Tidier => RoadDrawingTool.Active.Tidier;

        private static RoadSelection Selected => RoadDrawingTool.Active.Selection;

        private static RoadDrawingSettings Settings => RoadDrawingSettings.instance;

        private string Json => JsonUtility.ToJson(Component.Network);

        [SetUp]
        public void UseASlope()
        {
            Use(Sloped());
            Settings.Slope.Kind = SlopeKind.EaseEnds;
        }

        [Test]
        public void Preview_IsDecidedInOneStep()
        {
            Begin(TidyKind.Slope);
            string before = Json;
            Assert.That(PreviewCount(), Is.EqualTo(1));
            Assert.That(Tidier.Preview.Error, Is.EqualTo(EditError.None));
            Assert.That(Tidier.Before.SteepestGrade, Is.EqualTo(0.05).Within(1e-6));
            Assert.That(Tidier.After.SteepestGrade, Is.GreaterThan(0.05));

            Tidier.Decide();
            Assert.That(Road.Heights, Has.Count.EqualTo(2));
            AssertStopped();

            Undo.PerformUndo();
            Assert.That(Json, Is.EqualTo(before));
        }

        [Test]
        public void ChangedSettings_ReplaceThePreview()
        {
            Begin(TidyKind.Slope);
            Settings.Slope.Kind = SlopeKind.Hill;
            Settings.Slope.Rise = 5;
            Tidier.Refresh();

            Assert.That(Tidier.Preview.Network.Roads[0].Heights.Single().Height, Is.EqualTo(7).Within(1e-6));
            Assert.That(PreviewCount(), Is.EqualTo(1));
        }

        [Test]
        public void Enter_Decides()
        {
            Begin(TidyKind.Slope);
            Input.Key(KeyCode.Return);
            Assert.That(Road.Heights, Has.Count.EqualTo(2));
            AssertStopped();
        }

        [TestCase("escape")]
        [TestCase("cancel")]
        [TestCase("undo")]
        [TestCase("tool")]
        [TestCase("object")]
        [TestCase("newer")]
        [TestCase("selection")]
        [TestCase("press")]
        public void Stopping_PutsEverythingBack(string way)
        {
            Undo.RecordObject(Component.transform, "動かす");
            Component.transform.position = Vector3.up;
            Undo.FlushUndoRecordObjects();
            Begin(TidyKind.Slope);
            string before = Json;
            RoadTidier tidier = Tidier;
            switch (way)
            {
                case "escape":
                    Input.Key(KeyCode.Escape);
                    Assert.That(Selected.RoadIds, Has.Count.EqualTo(1));
                    break;
                case "cancel":
                    tidier.Cancel();
                    Assert.That(Selected.RoadIds, Has.Count.EqualTo(1));
                    break;
                case "undo":
                    Undo.PerformUndo();
                    break;
                case "tool":
                    ToolManager.RestorePreviousPersistentTool();
                    break;
                case "object":
                    Selection.activeObject = null;
                    ActiveEditorTracker.sharedTracker.ForceRebuild();
                    break;
                case "newer":
                    Component.Network.Version = RoadNetwork.CurrentVersion + 1;
                    Input.Move(new Vector3(-20, 0, 30));
                    Component.Network.Version = 1;
                    break;
                case "selection":
                    Selected.Clear();
                    Input.Move(new Vector3(-20, 0, 30));
                    break;
                case "press":
                    Input.Click(new Vector3(-20, 0, 30));
                    Assert.That(RoadDrawingTool.Active.Points, Has.Count.EqualTo(1));
                    break;
            }

            Assert.That(tidier.Kind, Is.Null);
            Assert.That(Json, Is.EqualTo(before));
            AssertNoPreview();
        }

        [Test]
        public void DeletedNetwork_StopsWithoutErrors()
        {
            Begin(TidyKind.Slope);
            RoadTidier tidier = Tidier;
            Object.DestroyImmediate(Component.gameObject);
            Input.Move(new Vector3(-20, 0, 30));
            Assert.That(tidier.Kind, Is.Null);
        }

        [Test]
        public void LookingAround_KeepsThePreview()
        {
            Begin(TidyKind.Slope);
            EditPreview preview = Tidier.Preview;
            Input.Move(new Vector3(20, 0, 0));
            Vector2 from = Input.PositionOf(new Vector3(20, 0, 10));
            Input.Drag(from, from + new Vector2(40, 0), 1);

            Assert.That(Tidier.Preview, Is.SameAs(preview));
            Assert.That(RoadDrawingTool.Active.Hover, Is.Null);
            Assert.That(RoadDrawingTool.Active.Snap, Is.Null);
            Assert.That(PreviewCount(), Is.EqualTo(1));
        }

        [Test]
        public void AnotherEdit_EndsThePreview()
        {
            Begin(TidyKind.Slope);
            Input.Key(KeyCode.PageUp);
            AssertStopped();
            Assert.That(NodeAt(Road.StartNodeId).y, Is.EqualTo(0.1f).Within(1e-5f));
        }

        [Test]
        public void WhyNot_ExplainsWhatToSelect()
        {
            Use(RoadTestScene.TwoRoads());
            Component.Edit(editor => editor.AddRoad(
                RoadTestScene.City, new[] { new Vec3(30, 0, 0), new Vec3(30, 0, 40) }));
            Component.Edit(editor => editor.AddRoad(
                RoadTestScene.City, new[] { new Vec3(50, 0, 0), new Vec3(50, 0, 40) }));
            RoadNetwork network = Component.Network;
            AssertUsable();

            foreach (Road road in network.Roads.Take(2))
            {
                Selected.ToggleRoad(network, road.Id);
            }

            AssertUsable();

            Selected.SelectRoad(network, RoadId);
            AssertUsable(TidyKind.Slope, TidyKind.Straighten, TidyKind.Copy);

            SelectNodes(network.Roads[2].StartNodeId, network.Roads[3].StartNodeId);
            AssertUsable();

            SelectNodes(network.Roads[2].EndNodeId, network.Roads[3].EndNodeId);
            AssertUsable(TidyKind.Connect);

            Use(Bent());
            Selected.Select(Component.Network, RoadPointId.Corner(RoadId, 0));
            Selected.Toggle(Component.Network, RoadPointId.Node(Road.EndNodeId));
            AssertUsable(TidyKind.Slope, TidyKind.Straighten);

            static void AssertUsable(params TidyKind[] expected)
            {
                foreach (TidyKind kind in Enum.GetValues(typeof(TidyKind)))
                {
                    Assert.That(Tidier.WhyNot(kind) == "", Is.EqualTo(expected.Contains(kind)), $"{kind}");
                }

                Tidier.Begin(TidyKind.Connect);
                Assert.That(Tidier.Kind != null, Is.EqualTo(expected.Contains(TidyKind.Connect)));
                Tidier.Cancel();
            }
        }

        [Test]
        public void EveryKind_MakesWhatThePreviewShowed([Values] TidyKind kind)
        {
            if (kind == TidyKind.Connect)
            {
                Use(RoadTestScene.TwoRoads());
                SelectNodes(Component.Network.Roads[0].EndNodeId, Component.Network.Roads[1].EndNodeId);
            }
            else
            {
                Use(Bent());
                Selected.SelectRoad(Component.Network, RoadId);
                Settings.Slope.Kind = SlopeKind.Hill;
            }

            string before = Json;
            Tidier.Begin(kind);
            Assert.That(Tidier.Preview.Error, Is.EqualTo(EditError.None));
            Assert.That(Tidier.After, Is.Not.Null);
            string shown = JsonUtility.ToJson(Tidier.Preview.Network);
            Assert.That(Json, Is.EqualTo(before));

            Tidier.Decide();
            Assert.That(Json, Is.EqualTo(shown));
            Assert.That(Json, Is.Not.EqualTo(before));
            AssertStopped();
        }

        [Test]
        public void Refused_ChangesNothing()
        {
            // 背中合わせの端をつなぐと、折り返しになる。
            Use(RoadTestScene.Network(RoadTestScene.City, new Vec3(0, 0, 0), new Vec3(30, 0, 0)));
            Component.Edit(editor => editor.AddRoad(
                RoadTestScene.City, new[] { new Vec3(50, 0, 0), new Vec3(80, 0, 0) }));
            SelectNodes(Component.Network.Roads[0].StartNodeId, Component.Network.Roads[1].EndNodeId);
            string before = Json;
            Tidier.Begin(TidyKind.Connect);
            Assert.That(Tidier.Preview.Error, Is.EqualTo(EditError.TooSharp));
            Assert.That(DrawingText.Error(EditError.TooSharp), Is.Not.EqualTo(DrawingText.Error(EditError.NotFound)));

            Tidier.Decide();
            Assert.That(Json, Is.EqualTo(before));
            Assert.That(Tidier.Kind, Is.EqualTo(TidyKind.Connect));
        }

        [TestCase("residential", "residential")]
        [TestCase("rural-narrow", "city-avenue")]
        public void Connect_ChoosesTheType(string second, string expected)
        {
            RoadNetwork network = RoadTestScene.Network("residential", new Vec3(0, 0, 0), new Vec3(80, 0, 0));
            RoadTestScene.Add(network, second, new Vec3(0, 0, 100), new Vec3(80, 0, 100));
            Use(network);
            Settings.TypeId = "city-avenue";
            SelectNodes(Component.Network.Roads[0].EndNodeId, Component.Network.Roads[1].EndNodeId);
            Tidier.Begin(TidyKind.Connect);
            Tidier.Decide();
            Assert.That(Component.Network.Roads.Last().TypeId, Is.EqualTo(second == expected ? second : expected));
        }

        [Test]
        public void Copy_LeavesTheSameSpaceBetweenTheRoads([Values] bool isOnLeft, [Values] bool isReversed)
        {
            // 2本目は向きが逆。
            Use(RoadTestScene.Network(RoadTestScene.City, new Vec3(0, 0, 0), new Vec3(40, 0, 0)));
            Component.Edit(editor => editor.AddRoad(
                "rural-narrow", new[] { new Vec3(80, 0, 0), new Vec3(40, 0, 0) }));
            foreach (Road road in Component.Network.Roads)
            {
                Selected.ToggleRoad(Component.Network, road.Id);
            }

            Settings.IsCopyOnLeft = isOnLeft;
            Settings.Copy.IsReversed = isReversed;
            Tidier.Begin(TidyKind.Copy);
            Tidier.Decide();

            Assert.That(Component.Network.Roads, Has.Count.EqualTo(4));
            foreach (Road road in Component.Network.Roads.Skip(2))
            {
                Assert.That(NodeAt(road.StartNodeId).z, Is.EqualTo(isOnLeft ? 13 : -13).Within(1e-4));
                Assert.That(NodeAt(road.EndNodeId).z, Is.EqualTo(isOnLeft ? 13 : -13).Within(1e-4));
            }
        }

        [Test]
        public void Panel_FollowsTheSelectionAndTheKind()
        {
            VisualElement panel = AddPanel();
            Assert.That(IsShown(panel), Is.False);

            Selected.SelectRoad(Component.Network, RoadId);
            panel = AddPanel();
            Assert.That(IsShown(panel));
            foreach (TidyKind kind in Enum.GetValues(typeof(TidyKind)))
            {
                Assert.That(panel.Q<Button>($"{kind}").enabledSelf, Is.EqualTo(Tidier.WhyNot(kind) == ""));
            }

            Tidier.Begin(TidyKind.Slope);
            panel = AddPanel();
            var ease = panel.Q<DoubleField>("Ease");
            Assert.That(IsShown(ease));
            Assert.That(IsShown(panel.Q<DoubleField>("Rise")), Is.False);
            ease.value = 25;
            Assert.That(Tidier.Preview.Network.Roads[0].Heights.Min(height => height.Distance), Is.EqualTo(20));

            panel.Q<PopupField<SlopeKind>>().value = SlopeKind.Hill;
            Assert.That(IsShown(ease), Is.False);
            Assert.That(IsShown(panel.Q<DoubleField>("Rise")));
            Assert.That(Tidier.Preview.Network.Roads[0].Heights, Has.Count.EqualTo(1));
        }

        [Test]
        public void Grade_IsShownBeforeAndAfter()
        {
            Component.Edit(editor => editor.MovePoints(
                new[] { RoadPointId.Node(Road.EndNodeId) }, new Vec3(0, -8, 0)));
            Selected.SelectRoad(Component.Network, RoadId);
            Settings.Slope.Kind = SlopeKind.Even;
            Tidier.Begin(TidyKind.Slope);
            Assert.That(
                DrawingText.GradeChange(Tidier.Before, Tidier.After), Is.EqualTo("いちばん急な勾配 5.0 % → 5.0 %"));
            Assert.That(DrawingText.GradeChange(null, Tidier.After), Is.EqualTo("いちばん急な勾配 5.0 %"));
            Assert.That(DrawingText.GradeChange(null, null), Is.Empty);

            VisualElement panel = AddPanel();
            Assert.That(IsShown(panel.Q<GradeGraph>()));
            Assert.That(panel.Q<Label>("Grade").text, Does.StartWith("いちばん急な勾配"));
        }

        [Test]
        public void DrawingSettings_AreHiddenWhileTheyAreNotUsed()
        {
            Assert.That(IsDrawingShown());
            Begin(TidyKind.Copy);
            Assert.That(IsDrawingShown(), Is.False);
            Tidier.Cancel();
            Assert.That(IsDrawingShown());

            // 端をつなぐときは、「種類」を使う。
            Use(RoadTestScene.TwoRoads());
            SelectNodes(Component.Network.Roads[0].EndNodeId, Component.Network.Roads[1].EndNodeId);
            Tidier.Begin(TidyKind.Connect);
            Assert.That(IsDrawingShown());

            static bool IsDrawingShown() =>
                IsShown(new RoadDrawingOverlay().CreatePanelContent().Q("Drawing"));
        }

        [Test]
        public void Graph_DrawsAnything()
        {
            Tidier.Cancel();
            Selected.SelectRoad(Component.Network, RoadId);
            Tidier.Begin(TidyKind.Slope);
            RoadProfile hill = Tidier.After;
            Use(RoadTestScene.Network(RoadTestScene.City, new Vec3(0, 0, 0), new Vec3(80, 0, 0)));
            Selected.SelectRoad(Component.Network, RoadId);
            Tidier.Begin(TidyKind.Slope);
            RoadProfile flat = Tidier.After;

            var graph = new GradeGraph();
            Input.View.rootVisualElement.Add(graph);
            foreach ((RoadProfile before, RoadProfile after) in new[]
                { (null, null), (null, hill), (hill, flat), (flat, flat), (flat, null) })
            {
                graph.Show(before, after);
                Input.Repaint();
            }

            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void PanelWithoutATool_IsHidden() => Assert.That(IsShown(TidyPanel.Create(() => null)), Is.False);

        [Test]
        public void OneKilometre_IsPreviewedQuickly()
        {
            Use(RoadTestScene.Network(RoadTestScene.City, Enumerable.Range(0, 12)
                .Select(i => new Vec3(i * 90, i % 3, i % 2 * 30)).ToArray()));
            Begin(TidyKind.Slope);
            double[] times = Enumerable.Range(0, 9).Select(_ =>
            {
                var watch = Stopwatch.StartNew();
                Tidier.Refresh();
                return watch.Elapsed.TotalMilliseconds;
            }).OrderBy(time => time).ToArray();
            TestContext.WriteLine($"1 km、角10個の坂の見本: {times[4]:F1} ms");
            Assert.That(times[4], Is.LessThan(50));
        }

        private static RoadNetwork Sloped() =>
            RoadTestScene.Network(RoadTestScene.City, new Vec3(0, 0, 0), new Vec3(80, 4, 0));

        private static bool IsShown(VisualElement element) => element.style.display.value == DisplayStyle.Flex;

        private void Begin(TidyKind kind)
        {
            Selected.SelectRoad(Component.Network, RoadId);
            Tidier.Begin(kind);
            Assert.That(Tidier.Kind, Is.EqualTo(kind));
        }

        private void SelectNodes(int first, int second)
        {
            Selected.Select(Component.Network, RoadPointId.Node(first));
            Selected.Toggle(Component.Network, RoadPointId.Node(second));
        }

        private void AssertStopped()
        {
            Assert.That(Tidier.Kind, Is.Null);
            AssertNoPreview();
        }

        /// <summary>入力欄の変更は、画面に付いているときだけ伝わる。</summary>
        private VisualElement AddPanel()
        {
            VisualElement panel = TidyPanel.Create(() => RoadDrawingTool.Active);
            Input.View.rootVisualElement.Add(panel);
            return panel;
        }
    }
}
