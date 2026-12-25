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
    /// <summary>交差点の設備を変える欄。原点で、街の2車線が2本、直角に交わる。</summary>
    public class JunctionPanelTests : RoadEditingFixture
    {
        private const string Change = "設備を変える";
        private static readonly string[] Rows = { "Control", "Mouth", "Crosswalk", "StopLine", "StopSign", "Reset" };

        private IReadOnlyList<RoadMenuItem> _shown;
        private System.Action<IReadOnlyList<RoadMenuItem>> _present;
        private VisualElement _panel;

        private string Json => JsonUtility.ToJson(Component.Network);

        [SetUp]
        public void Prepare()
        {
            _present = RoadMenu.Present;
            RoadMenu.Present = items => _shown = items;
            Use(Crossed(RoadTestScene.City));
        }

        [TearDown]
        public void RestoreTheMenu() => RoadMenu.Present = _present;

        [Test]
        public void Menu_OpensThePanel_AndTheControlIsUndoneInOneStep()
        {
            Assert.That(IsVisible, Is.False);
            Open();
            Assert.That(IsVisible);
            Assert.That(RoadDrawingTool.Active.Selection.IsEmpty, "道路の欄と重ならない");
            Assert.That(Control.text, Is.EqualTo("自動（信号）"));
            Assert.That(Note("Control"), Does.Contain("信号機は、次の更新で付きます"));
            string before = Json;

            Control.value = JunctionControl.Stop;
            Assert.That(Junction().Control, Is.EqualTo(JunctionControl.Stop));
            Assert.That(Note("Control"), Is.Empty);
            Assert.That(Component.Objects, Is.Not.Null, "標識のモデルの組が入る");
            Undo.PerformUndo();
            Assert.That(Json, Is.EqualTo(before));
        }

        [Test]
        public void OneMouthOrAll_AreChanged()
        {
            Open();
            Assert.That(Field<int>("Mouth").choices, Is.EqualTo(new[] { 0, 1, 2, 3, 4 }));
            Assert.That(Choice("Crosswalk").text, Is.EqualTo("自動（あり）"));

            Field<int>("Mouth").value = 2;
            Choice("Crosswalk").value = EquipmentChoice.Off;
            Assert.That(Crosswalks(), Is.EqualTo(new[] { true, false, true, true }));
            Assert.That(Choice("Crosswalk").showMixedValue, Is.False);

            Field<int>("Mouth").value = 0;
            Assert.That(Choice("Crosswalk").showMixedValue);
            string half = Json;
            Choice("Crosswalk").value = EquipmentChoice.Off;
            Assert.That(Crosswalks(), Is.All.False);
            Assert.That(Choice("Crosswalk").showMixedValue, Is.False);
            Undo.PerformUndo();
            Assert.That(Json, Is.EqualTo(half));

            Refresh();
            Choice("Crosswalk").value = EquipmentChoice.Auto;
            Assert.That(Component.Network.JunctionEdits, Is.Empty, "混ざった値から、すべて自動に戻せる");
        }

        [Test]
        public void Rows_StayInPlace_AndExplainWhyTheyAreOff()
        {
            Open();
            string[] rows = RowNames();
            Assert.That(rows, Is.EqualTo(Rows));
            Assert.That(Choice("StopSign").enabledSelf, Is.False);
            Assert.That(Note("StopSign"), Is.EqualTo("種類を「止まれ」にすると使えます"));

            foreach (JunctionControl control in new[] { JunctionControl.Stop, JunctionControl.None, JunctionControl.Signal })
            {
                Control.value = control;
                Assert.That(RowNames(), Is.EqualTo(rows));
                Assert.That(Choice("StopSign").enabledSelf, Is.EqualTo(control == JunctionControl.Stop));
            }
        }

        [Test]
        public void MouthWithoutEntry_CannotStop()
        {
            RoadNetwork network = Crossed(RoadTestScene.City);
            Use(network);
            var oneWay = StandardRoadTypes.All.First(type => type.Id == RoadTestScene.City).Clone();
            oneWay.Id = "one-way";
            foreach (SectionBand band in oneWay.Ground.Bands.Where(band => band.Kind == BandKind.Lane))
            {
                band.Direction = LaneDirection.Forward;
            }

            var catalog = ScriptableObject.CreateInstance<RoadTypeCatalog>();
            foreach (RoadType type in StandardRoadTypes.All.Append(oneWay))
            {
                var asset = ScriptableObject.CreateInstance<RoadTypeAsset>();
                asset.Type = type;
                catalog.Types.Add(asset);
            }

            Component.Types = catalog;
            Component.Edit(editor => editor.SetType(network.Roads[0].Id, oneWay.Id));
            Open();
            int leaving = Junction().Mouths.ToList()
                .FindIndex(mouth => mouth.RoadId == network.Roads[0].Id && mouth.LeavesForward);
            Field<int>("Mouth").value = leaving + 1;
            Assert.That(Choice("StopLine").enabledSelf, Is.False);
            Assert.That(Note("StopLine"), Is.EqualTo("この口から入る車線がありません"));
            Assert.That(Choice("Crosswalk").enabledSelf);
        }

        [Test]
        public void WhatDoesNotFit_IsExplained()
        {
            RoadNetwork network = RoadTestScene.Network(RoadTestScene.City, new Vec3(-50, 0, 0), new Vec3(50, 0, 0));
            RoadTestScene.Add(network, RoadTestScene.City, new Vec3(0, 0, -11), new Vec3(0, 0, 50));
            Use(network);
            Open();
            Assert.That(Note("Crosswalk"), Is.EqualTo("道路が短く、入りません"));
            Assert.That(Choice("Crosswalk").enabledSelf);
        }

        [Test]
        public void TextThatDoesNotFit_IsExplained()
        {
            RoadNetwork network = RoadTestScene.Network(RoadTestScene.City, new Vec3(-50, 0, 0), new Vec3(50, 0, 0));
            RoadTestScene.Add(network, RoadTestScene.City, new Vec3(0, 0, -17), new Vec3(0, 0, 50));
            Use(network);
            Open();
            Control.value = JunctionControl.Stop;
            JunctionMouth mouth = Junction().Mouths.Single(
                item => item.RoadId == network.Roads[1].Id && !item.LeavesForward);
            Assert.That(mouth.Layout.Equipment.HasStopSign);
            Assert.That(mouth.Layout.TextStart, Is.Null);
            Assert.That(Note("StopSign"), Is.EqualTo("場所が足りず、文字は入りません"));

            Choice("StopSign").value = EquipmentChoice.Off;
            Assert.That(Note("StopSign"), Is.Empty);
        }

        [Test]
        public void Reset_ClearsEverything()
        {
            Open();
            Assert.That(_panel.Q<Button>("Reset").enabledSelf, Is.False);
            Control.value = JunctionControl.Stop;
            Choice("StopLine").value = EquipmentChoice.Off;
            Click(_panel.Q<Button>("Reset"));
            Assert.That(Component.Network.JunctionEdits, Is.Empty);
            Assert.That(Control.text, Is.EqualTo("自動（信号）"));
            Assert.That(_panel.Q<Button>("Reset").enabledSelf, Is.False);
        }

        [Test]
        public void NewerData_HidesThePanel()
        {
            Open();
            Component.Network.Version = RoadNetwork.CurrentVersion + 1;
            Assert.That(IsVisible, Is.False);
        }

        [Test]
        public void Panel_ClosesByEscape_AnotherSelection_AndWhenTheJunctionIsGone()
        {
            Open();
            Input.Key(KeyCode.Escape);
            Assert.That(IsVisible, Is.False);

            Open();
            Input.Click(new Vector3(35, 0, 0), EventModifiers.Shift);
            Assert.That(IsVisible, Is.False, "ほかの道路を選んだ");

            Open();
            Component.Edit(editor => editor.RemoveRoad(Component.Network.Roads[1].Id));
            Input.Repaint();
            Assert.That(IsVisible, Is.False);
            Assert.That(RoadDrawingTool.Active.SelectedJunction.IsEmpty);
        }

        [Test]
        public void MergedAndSplit_FollowsThePlaceThatWasClicked()
        {
            RoadNetwork network = Crossed(RoadTestScene.City);
            RoadTestScene.Add(network, RoadTestScene.City, new Vec3(45, 0, -30), new Vec3(45, 0, 30));
            Use(network);
            Component.Edit(editor => editor.MoveNode(network.Roads[0].EndNodeId, new Vec3(90, 0, 0)));
            Open(new Vector3(45, 0, 0));
            int place = Selected().Id;
            Assert.That(Selected().Position.X, Is.EqualTo(45).Within(0.01));

            Move(-37);
            Assert.That(Selected().PlaceIds.Count, Is.EqualTo(2));
            Assert.That(Selected().PlaceIds, Does.Contain(place));
            Move(37);
            Assert.That(Selected().PlaceIds, Is.EqualTo(new[] { place }));

            void Move(double x) => Component.Edit(editor => editor.MovePoints(
                new[]
                {
                    RoadPointId.Node(network.Roads[2].StartNodeId), RoadPointId.Node(network.Roads[2].EndNodeId),
                },
                new Vec3(x, 0, 0)));
        }

        private static RoadNetwork Crossed(string other)
        {
            RoadNetwork network = RoadTestScene.Network(RoadTestScene.City, new Vec3(-50, 0, 0), new Vec3(50, 0, 0));
            RoadTestScene.Add(network, other, new Vec3(0, 0, -30), new Vec3(0, 0, 50));
            return network;
        }

        private PopupField<JunctionControl> Control => Field<JunctionControl>("Control");

        private bool IsVisible
        {
            get
            {
                Refresh();
                return _panel.style.display.value != DisplayStyle.None;
            }
        }

        private void Open(Vector3 place = default)
        {
            _shown = null;
            Input.RightClick(place);
            Assert.That(_shown, Is.Not.Null, "メニューが出ない");
            _shown.Single(item => item.Path == Change).Run();
            Refresh();
        }

        /// <summary>欄を作り直して、今の様子を出す。画面では0.2秒ごとに変わる。</summary>
        private void Refresh()
        {
            _panel?.RemoveFromHierarchy();
            _panel = JunctionPanel.Create(() => RoadDrawingTool.Active);
            Input.View.rootVisualElement.Add(_panel);
        }

        private PopupField<T> Field<T>(string name) => _panel.Q<PopupField<T>>(name);

        private PopupField<EquipmentChoice> Choice(string name) => Field<EquipmentChoice>(name);

        private string Note(string name) => _panel.Q<Label>(name + "Note").text;

        private string[] RowNames() => _panel.Children()
            .Where(row => Rows.Contains(row.name) && row.style.display.value != DisplayStyle.None)
            .Select(row => row.name).ToArray();

        private Junction Junction() => Component.Index.JunctionsOf(Component.Network.Roads[0].Id).Single();

        private Junction Selected() => RoadDrawingTool.Active.SelectedJunction.Find(Component.Index);

        private bool[] Crosswalks() =>
            Junction().Mouths.Select(mouth => mouth.Layout.Equipment.HasCrosswalk).ToArray();
    }
}
