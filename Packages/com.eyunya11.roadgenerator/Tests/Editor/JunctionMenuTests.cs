using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using RoadGenerator.Core;
using RoadGenerator.UnityRuntime;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace RoadGenerator.UnityEditorTools.Tests
{
    public class JunctionMenuTests : RoadEditingFixture
    {
        private const string Ignore = "交差点にしない";
        private const string Restore = "交差点にする";
        private const string AddOverlap = "重なりを交差点にする";

        private IReadOnlyList<RoadMenuItem> _shown;
        private System.Action<IReadOnlyList<RoadMenuItem>> _present;

        [SetUp]
        public void ReplaceTheMenu()
        {
            _present = RoadMenu.Present;
            RoadMenu.Present = items => _shown = items;
        }

        [TearDown]
        public void RestoreTheMenu() => RoadMenu.Present = _present;

        [Test]
        public void Junction_IsIgnoredAndRestored()
        {
            Use(Crossed(1));
            string before = JsonUtility.ToJson(Component.Network);
            int id = Component.Network.Crossings.Single().Id;
            Assert.That(RoadTestScene.Junctions(Component), Has.Length.EqualTo(1));

            Open(Vector3.zero);
            Assert.That(JunctionItems(), Is.EqualTo(new[] { (Ignore, true) }));
            Item(Ignore).Run();
            Assert.That(RoadTestScene.Junctions(Component), Is.Empty);
            Assert.That(Component.Network.Roads.SelectMany(road => Component.Index.GapsOf(road.Id)), Is.Empty);

            Open(Vector3.zero);
            Assert.That(JunctionItems(), Is.EqualTo(new[] { (Restore, true) }));
            Undo.PerformUndo();
            Component.RebuildAll();
            Assert.That(JsonUtility.ToJson(Component.Network), Is.EqualTo(before));
            Assert.That(RoadTestScene.Junctions(Component), Has.Length.EqualTo(1));

            Undo.PerformRedo();
            Component.RebuildAll();
            Open(Vector3.zero);
            Item(Restore).Run();
            Assert.That(
                RoadTestScene.Junctions(Component).Select(junction => junction.name), Is.EqualTo(new[] { $"交差点 {id}" }));
        }

        [Test]
        public void OtherPlaces_ExplainOrOfferNothing()
        {
            RoadNetwork network = Crossed(0);
            RoadTestScene.Add(network, "residential", new Vec3(20, 0, 0), new Vec3(20, 0, 30));
            RoadTestScene.Add(network, RoadTestScene.City, new Vec3(-20, 6, -30), new Vec3(-20, 6, 30));
            Use(network);

            Open(new Vector3(20, 0, 0));
            Assert.That(JunctionItems(), Is.EqualTo(new[] { ("交差点にしない（道路の端がつながっているため）", false) }));
            Open(new Vector3(-20, 6, 0));
            Assert.That(JunctionItems(), Is.Empty, "立体交差");
            Open(Vector3.zero);
            Assert.That(JunctionItems(), Is.Empty, "道路の途中");
        }

        [Test]
        public void ClickedOverlap_BecomesAJunction()
        {
            Use(Forget(Crossed(3)));
            Assert.That(RoadTestScene.Junctions(Component), Is.Empty);
            Open(new Vector3(20, 0, 0));
            Assert.That(JunctionItems(), Is.EqualTo(new[] { (AddOverlap, true) }));
            Item(AddOverlap).Run();
            Assert.That(Component.Network.Crossings.Single().Position.X, Is.EqualTo(20).Within(1e-3));
            Assert.That(RoadTestScene.Junctions(Component), Has.Length.EqualTo(1));
            Open(new Vector3(20, 0, 0));
            Assert.That(JunctionItems(), Is.EqualTo(new[] { (Ignore, true) }));
        }

        [Test]
        public void Overlaps_AreAddedFromThePanelAndTheInspector()
        {
            Use(Forget(Crossed(3)));
            string before = JsonUtility.ToJson(Component.Network);
            Input.Click(new Vector3(0, 0, 20), EventModifiers.Shift);
            VisualElement panel = SelectionPanel.Create(() => RoadDrawingTool.Active);
            Input.View.rootVisualElement.Add(panel);
            var button = panel.Q<Button>("Overlaps");
            Assert.That(button.text, Is.EqualTo("重なりを交差点にする（1か所）"));
            Click(button);
            Assert.That(Component.Network.Crossings, Has.Count.EqualTo(1));
            Assert.That(button.text, Is.EqualTo("重なりを交差点にする（0か所）"));
            Assert.That(button.enabledSelf, Is.False);
            string half = JsonUtility.ToJson(Component.Network);

            Editor editor = Editor.CreateEditor(Component);
            VisualElement root = editor.CreateInspectorGUI();
            var box = root.Q<HelpBox>("Overlaps");
            Assert.That(box.text, Is.EqualTo("交差点になっていない重なりが 2か所あります"));
            Undo.IncrementCurrentGroup();
            RoadNetworkComponentEditor.AddCrossings(Component);
            Undo.FlushUndoRecordObjects();
            Undo.IncrementCurrentGroup();
            Assert.That(RoadTestScene.Junctions(Component), Has.Length.EqualTo(3));
            Object.DestroyImmediate(editor);
            Assert.That(IsOffered(out _), Is.False);

            Undo.PerformUndo();
            Assert.That(JsonUtility.ToJson(Component.Network), Is.EqualTo(half));
            Undo.PerformUndo();
            Assert.That(JsonUtility.ToJson(Component.Network), Is.EqualTo(before));
        }

        [Test]
        public void NewerData_CannotBeChanged()
        {
            RoadNetwork network = Forget(Crossed(1));
            network.Version = RoadNetwork.CurrentVersion + 1;
            Component.Network = network;
            Assert.That(IsOffered(out Button add));
            Assert.That(add.enabledSelf, Is.False);
        }

        private bool IsOffered(out Button add)
        {
            Editor editor = Editor.CreateEditor(Component);
            var box = editor.CreateInspectorGUI().Q<HelpBox>("Overlaps");
            Object.DestroyImmediate(editor);
            add = box.Q<Button>();
            return box.style.display.value != DisplayStyle.None;
        }

        /// <summary>東西の道路と、20 mおきに交わる道路。</summary>
        private static RoadNetwork Crossed(int count)
        {
            RoadNetwork network = RoadTestScene.Network(RoadTestScene.City, new Vec3(-50, 0, 0), new Vec3(50, 0, 0));
            for (int i = 0; i < count; i++)
            {
                RoadTestScene.Add(network, "residential", new Vec3(i * 20, 0, -30), new Vec3(i * 20, 0, 30));
            }

            return network;
        }

        /// <summary>交わりを記録しない頃のデータにする。</summary>
        private static RoadNetwork Forget(RoadNetwork network)
        {
            network.Crossings.Clear();
            network.Version = 3;
            return network;
        }

        private void Open(Vector3 position)
        {
            _shown = null;
            Input.RightClick(position);
            Assert.That(_shown, Is.Not.Null, "メニューが出ない");
        }

        private RoadMenuItem Item(string path) => _shown.Single(item => item.Path == path);

        private (string, bool)[] JunctionItems() => _shown.Where(item => item.Path.Contains("交差点"))
            .Select(item => (item.Path, item.IsEnabled)).ToArray();
    }
}
