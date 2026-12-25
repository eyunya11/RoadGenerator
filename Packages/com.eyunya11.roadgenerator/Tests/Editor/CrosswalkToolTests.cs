using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using RoadGenerator.Core;
using UnityEditor;
using UnityEngine;

namespace RoadGenerator.UnityEditorTools.Tests
{
    /// <summary>道路の途中の横断歩道の操作。X方向の道路が、x = 0で別の道路と交わる。</summary>
    public class CrosswalkToolTests : RoadEditingFixture
    {
        private const float StartX = -30;
        private const string Add = "横断歩道を付ける";
        private const string Remove = "横断歩道を消す";

        private IReadOnlyList<RoadMenuItem> _shown;
        private System.Action<IReadOnlyList<RoadMenuItem>> _present;

        private string Json => JsonUtility.ToJson(Component.Network);

        private double Distance => Component.Network.Crosswalks.Single().Distance;

        [SetUp]
        public void PrepareTheRoads()
        {
            _present = RoadMenu.Present;
            RoadMenu.Present = items => _shown = items;
            RoadNetwork network = RoadTestScene.Network(RoadTestScene.City, new Vec3(StartX, 0, 0), new Vec3(100, 0, 0));
            RoadTestScene.Add(network, RoadTestScene.City, new Vec3(0, 0, -30), new Vec3(0, 0, 50));
            Use(network);
        }

        [TearDown]
        public void RestoreTheMenu() => RoadMenu.Present = _present;

        [Test]
        public void Menu_AddsAndRemovesWhereItWasClicked()
        {
            string before = Json;
            Open(50);
            Item(Add).Run();
            Assert.That(Distance, Is.EqualTo(50 - StartX).Within(0.2));

            Open(51);
            Assert.That(Items(), Is.EqualTo(new[] { (Remove, true) }));
            Item(Remove).Run();
            Assert.That(Component.Network.Crosswalks, Is.Empty);
            Undo.PerformUndo();
            Assert.That(Component.Network.Crosswalks, Has.Count.EqualTo(1));
            Undo.PerformUndo();
            Assert.That(Json, Is.EqualTo(before));
        }

        [Test]
        public void Menu_ExplainsWhyItCannotBeAdded()
        {
            Open(16);
            Assert.That(Items(), Is.EqualTo(new[] { ($"{Add}（交差点か道路の端に近いため）", false) }));
            Open(97);
            Assert.That(Items(), Is.EqualTo(new[] { ($"{Add}（交差点か道路の端に近いため）", false) }));
            Open(0);
            Assert.That(Items(), Is.Empty, "交差点の中");

            Open(50);
            Item(Add).Run();
            Open(57);
            Assert.That(Items(), Is.EqualTo(new[] { ($"{Add}（ほかの横断歩道に近いため）", false) }));
        }

        [Test]
        public void Dragging_MovesItAlongTheRoad()
        {
            AddAt(50);
            string before = Json;
            Pull(At(50), At(60) + new Vector3(0, 0, 3));
            Assert.That(Json, Is.EqualTo(before), "離すまで変わらない");
            Assert.That(PreviewCount(), Is.GreaterThan(0));
            Input.Release(At(60) + new Vector3(0, 0, 3), EventModifiers.None);
            Assert.That(Distance, Is.EqualTo(90).Within(0.2));
            Assert.That(Component.Network.Roads[0].Corners, Is.Empty, "道路は曲がらない");
            Undo.PerformUndo();
            Assert.That(Json, Is.EqualTo(before));
        }

        [Test]
        public void Dragging_StopsBeforeTheJunction_AndEscapeCancels()
        {
            AddAt(50);
            string before = Json;
            Pull(At(50), At(5));
            Input.Key(KeyCode.Escape);
            Assert.That(Json, Is.EqualTo(before));
            AssertNoPreview();

            double mouth = Component.Index.GapsOf(RoadId).Single().End;
            Drag(At(50), At(8), EventModifiers.None);
            Assert.That(Distance, Is.GreaterThan(mouth + 5).And.LessThan(mouth + 9));
        }

        [Test]
        public void ClickingTheMark_ChangesNothing()
        {
            AddAt(50);
            string before = Json;
            Input.Click(At(50));
            Assert.That(Json, Is.EqualTo(before));
            Assert.That(RoadDrawingTool.Active.Points, Is.Empty, "道路を引き始めない");
        }

        private static Vector3 At(float x) => new Vector3(x, 0, 0);

        /// <summary>横断歩道を足し、その道路を選んで、印を出す。</summary>
        private void AddAt(float x)
        {
            Assert.That(Component.Edit(editor => editor.AddCrosswalk(RoadId, x - StartX)).Success);
            Input.Click(At(80), EventModifiers.Shift);
            Assert.That(RoadDrawingTool.Active.Selection.RoadIds, Is.EqualTo(new[] { RoadId }));
        }

        private void Open(float x)
        {
            _shown = null;
            Input.RightClick(At(x));
            Assert.That(_shown, Is.Not.Null, "メニューが出ない");
        }

        private RoadMenuItem Item(string path) => _shown.Single(item => item.Path == path);

        private (string, bool)[] Items() => _shown.Where(item => item.Path.StartsWith("横断歩道"))
            .Select(item => (item.Path, item.IsEnabled)).ToArray();
    }
}
