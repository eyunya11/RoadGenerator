using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using RoadGenerator.Core;
using RoadGenerator.UnityRuntime;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace RoadGenerator.UnityEditorTools.Tests
{
    /// <summary>交差点の設備の欄のうち、信号の段。原点で、街の2車線が2本、直角に交わる。</summary>
    public class SignalPanelTests : RoadEditingFixture
    {
        private const string BadSeconds = "0より大きく600以下の秒数を入れてください";
        private const string BadTime = "時刻は 23:20 の形で入れてください";

        private static readonly string[] Texts = { "MainGreen", "OtherGreen", "Yellow", "AllRed", "NightStart", "NightEnd" };

        private IReadOnlyList<RoadMenuItem> _shown;
        private System.Action<IReadOnlyList<RoadMenuItem>> _present;
        private VisualElement _panel;

        private string Json => JsonUtility.ToJson(Component.Network);

        private SignalEdit Signal => Junction().Signal;

        private string Note => _panel.Q<Label>("SignalNote").text;

        [SetUp]
        public void Prepare()
        {
            _present = RoadMenu.Present;
            RoadMenu.Present = items => _shown = items;
            Use(Crossed());
        }

        [TearDown]
        public void RestoreTheMenu() => RoadMenu.Present = _present;

        [Test]
        public void Automatic_IsShownFaintly()
        {
            Open();
            Assert.That(Texts.Select(name => Text(name).value), Is.All.Empty);
            Assert.That(Texts.Take(4).Select(Hint), Is.EqualTo(new[] { "40", "25", "3", "2" }));
            Assert.That(Hint("NightStart"), Does.Match("^23:[0-5][0-9]$"));
            Assert.That(Hint("NightEnd"), Is.EqualTo("5:00"));
            Assert.That(_panel.Q<Label>("Cycle").text, Is.EqualTo("1周 75秒"));
            Assert.That(Choice<EquipmentChoice>("Night").text, Is.EqualTo("自動（あり）"));
            Assert.That(Choice<SignalStyle>("SignalStyle").text, Is.EqualTo("横型"));
            string age = JunctionObjects.AutomaticAge(Junction(), SignalAge.Auto) == SignalAge.Old ? "古い型" : "新しい型";
            Assert.That(Choice<SignalAge>("SignalAge").text, Is.EqualTo($"自動（{age}）"));
            Assert.That(Note, Is.Empty);
        }

        [TestCase("50", 50, "50")]
        [TestCase("５０", 50, "50")]
        [TestCase(" 42.5 ", 42.5, "42.5")]
        [TestCase("600", 600, "600")]
        public void Seconds_AreChanged_AndUndoneInOneStep(string input, double expected, string shown)
        {
            Open();
            string before = Json;
            Enter("MainGreen", input);
            Assert.That(Signal.MainGreen, Is.EqualTo(expected));
            Assert.That(Text("MainGreen").value, Is.EqualTo(shown));
            Assert.That(_panel.Q<Label>("Cycle").text, Is.EqualTo($"1周 {expected + 35}秒"));
            Undo.PerformUndo();
            Assert.That(Json, Is.EqualTo(before));

            Undo.PerformRedo();
            Refresh();
            Enter("MainGreen", "");
            Assert.That(Component.Network.JunctionEdits, Is.Empty);
            Assert.That(Hint("MainGreen"), Is.EqualTo("40"));
        }

        [Test]
        public void EachField_ChangesItsOwnValue()
        {
            Open();
            Enter("OtherGreen", "31");
            Enter("Yellow", "4");
            Enter("AllRed", "1");
            Enter("NightStart", "22:30");
            Enter("NightEnd", "6:15");
            Choice<SignalStyle>("SignalStyle").value = SignalStyle.Vertical;
            Choice<SignalAge>("SignalAge").value = SignalAge.Old;
            Choice<EquipmentChoice>("Night").value = EquipmentChoice.On;
            var expected = new SignalEdit
            {
                OtherGreen = 31, Yellow = 4, AllRed = 1, NightStart = 22.5, NightEnd = 6.25,
                Style = SignalStyle.Vertical, Age = SignalAge.Old, Night = EquipmentChoice.On,
            };
            Assert.That(Signal.IsSame(expected), JsonUtility.ToJson(Signal));
            Assert.That(Text("NightEnd").value, Is.EqualTo("6:15"));

            Click(_panel.Q<Button>("Reset"));
            Assert.That(Component.Network.JunctionEdits, Is.Empty, "すべて自動に戻す");
            Assert.That(Text("Yellow").value, Is.Empty);
        }

        [TestCase("MainGreen", "abc", BadSeconds)]
        [TestCase("MainGreen", "0", BadSeconds)]
        [TestCase("MainGreen", "-3", BadSeconds)]
        [TestCase("MainGreen", "601", BadSeconds)]
        [TestCase("MainGreen", "NaN", BadSeconds)]
        [TestCase("AllRed", "∞", BadSeconds)]
        [TestCase("NightStart", "25:00", BadTime)]
        [TestCase("NightStart", "24:00", BadTime)]
        [TestCase("NightStart", "12:60", BadTime)]
        [TestCase("NightStart", "9時", BadTime)]
        [TestCase("NightStart", "9", BadTime)]
        [TestCase("NightEnd", "-1:00", BadTime)]
        public void WrongInput_IsRefusedWithAReason(string name, string input, string reason)
        {
            Open();
            string good = name.StartsWith("Night") ? "4:20" : "33";
            Enter(name, good);
            string before = Json;
            Enter(name, input);
            Assert.That(Json, Is.EqualTo(before));
            Assert.That(Text(name).value, Is.EqualTo(good));
            Assert.That(Note, Is.EqualTo(reason));

            Enter("Yellow", "4");
            Assert.That(Note, Is.Empty, "正しく入れたら消える");
        }

        [Test]
        public void Midnight_AndEqualTimes()
        {
            Open();
            Enter("NightStart", "0:00");
            Assert.That(Signal.NightStart, Is.EqualTo(24));
            Assert.That(Text("NightStart").value, Is.EqualTo("0:00"));
            Enter("NightEnd", "０：００");
            Assert.That(Signal.NightEnd, Is.Zero);
            Assert.That(Note, Does.Contain("違う時刻"));
        }

        [Test]
        public void Rows_AreGrayWhenTheyDoNothing_AndStayInPlace()
        {
            Open();
            int count = _panel.Q("Signal").childCount;
            Assert.That(Text("NightStart").enabledInHierarchy);
            Choice<EquipmentChoice>("Night").value = EquipmentChoice.Off;
            Assert.That(Text("NightStart").enabledInHierarchy, Is.False);
            Assert.That(Text("NightEnd").enabledInHierarchy, Is.False);
            Assert.That(Text("MainGreen").enabledInHierarchy);

            foreach (JunctionControl control in new[] { JunctionControl.Stop, JunctionControl.None })
            {
                Choice<JunctionControl>("Control").value = control;
                Assert.That(Texts.Select(name => Text(name).enabledInHierarchy), Is.All.False);
                Assert.That(Choice<SignalStyle>("SignalStyle").enabledInHierarchy, Is.False);
                Assert.That(Choice<SignalAge>("SignalAge").enabledInHierarchy, Is.False);
                Assert.That(Choice<EquipmentChoice>("Night").enabledInHierarchy, Is.False);
                Assert.That(Note, Is.EqualTo("種類を「信号」にすると使えます"));
                Assert.That(_panel.Q("Signal").childCount, Is.EqualTo(count));
                Assert.That(_panel.Q("Signal").Children().All(row => row.style.display.value != DisplayStyle.None));
            }
        }

        [Test]
        public void Notes_FollowTheirOrder()
        {
            RoadNetwork network = RoadTestScene.Network(RoadTestScene.City, new Vec3(-50, 0, 0), new Vec3(150, 0, 0));
            RoadTestScene.Add(network, RoadTestScene.City, new Vec3(0, 0, -30), new Vec3(0, 0, 50));
            RoadTestScene.Add(network, RoadTestScene.City, new Vec3(80, 0, -50), new Vec3(80, 0, 50));
            Use(network);
            Component.Types = WithAWideRoad();
            Component.Edit(editor => editor.SetType(RoadId, "wide"));
            Open();
            Assert.That(Note, Is.EqualTo("歩行者が渡れるように、ほかの青を28秒に延ばしています"));
            Assert.That(Hint("OtherGreen"), Is.EqualTo("28"));
            Enter("Yellow", "0");
            Assert.That(Note, Is.EqualTo(BadSeconds));
            Enter("OtherGreen", "30");
            Assert.That(Note, Is.EqualTo("隣の信号まで80 mです（150 m以上が目安）"));
        }

        [UnityTest]
        public IEnumerator Draft_SurvivesTheRefresh()
        {
            Open();
            Type("MainGreen", "12");
            int place = Junction().Id;
            Component.Edit(editor => editor.SetSignal(place, new SignalEdit { Yellow = 5 }));
            double end = EditorApplication.timeSinceStartup + 5;
            while (Text("Yellow").value != "5" && EditorApplication.timeSinceStartup < end)
            {
                yield return null;
            }

            Assert.That(Text("Yellow").value, Is.EqualTo("5"), "欄が更新されない");
            Assert.That(Typed("MainGreen"), Is.EqualTo("12"));
        }

        [Test]
        public void ButtonOfACrosswalk_IsAddedAndRemoved()
        {
            const string add = "押しボタン式の信号を付ける";
            const string remove = "押しボタン式の信号を外す";
            Use(RoadTestScene.TwoRoads());
            Component.Edit(editor => editor.AddCrosswalk(RoadId, 40));
            Vector3 place = Component.Index.Shape(RoadId).PointAt(40).Position.ToVector3();
            string before = Json;
            RightClick(place);
            Assert.That(ButtonItems(), Is.EqualTo(new[] { add }));
            Run(add);
            Assert.That(Component.Network.Crosswalks.Single().HasButton);
            Assert.That(Component.Objects, Is.Not.Null, "信号のモデルの組が入る");

            RightClick(place);
            Assert.That(ButtonItems(), Is.EqualTo(new[] { remove }));
            Undo.PerformUndo();
            Assert.That(Json, Is.EqualTo(before));
            Undo.PerformRedo();
            RightClick(place);
            Run(remove);
            Assert.That(Component.Network.Crosswalks.Single().HasButton, Is.False);
        }

        [Test]
        public void Inspector_ChangesTheAges()
        {
            Editor editor = Editor.CreateEditor(Component);
            VisualElement root = editor.CreateInspectorGUI();
            Input.View.rootVisualElement.Add(root);
            var ages = root.Q<PopupField<SignalAge>>("SignalAges");
            Assert.That(ages.text, Is.EqualTo("混ぜる"));
            ages.value = SignalAge.New;
            Assert.That(Component.SignalAges, Is.EqualTo(SignalAge.New));
            Undo.PerformUndo();
            Assert.That(Component.SignalAges, Is.EqualTo(SignalAge.Auto));
            root.RemoveFromHierarchy();
            Object.DestroyImmediate(editor);
        }

        private static RoadNetwork Crossed()
        {
            RoadNetwork network = RoadTestScene.Network(RoadTestScene.City, new Vec3(-50, 0, 0), new Vec3(50, 0, 0));
            RoadTestScene.Add(network, RoadTestScene.City, new Vec3(0, 0, -30), new Vec3(0, 0, 50));
            return network;
        }

        /// <summary>車道の幅が26 mの種類「wide」を足した一覧。</summary>
        private static RoadTypeCatalog WithAWideRoad()
        {
            RoadType wide = StandardRoadTypes.All.First(type => type.Id == RoadTestScene.City).Clone();
            wide.Id = "wide";
            wide.Ground.Bands.Clear();
            Add(BandKind.Sidewalk, 2, LaneDirection.Forward);
            Add(BandKind.Shoulder, 0.5, LaneDirection.Forward);
            Add(BandKind.Lane, 6.25, LaneDirection.Forward);
            Add(BandKind.Lane, 6.25, LaneDirection.Forward);
            Add(BandKind.Lane, 6.25, LaneDirection.Backward);
            Add(BandKind.Lane, 6.25, LaneDirection.Backward);
            Add(BandKind.Shoulder, 0.5, LaneDirection.Forward);
            Add(BandKind.Sidewalk, 2, LaneDirection.Forward);
            var catalog = ScriptableObject.CreateInstance<RoadTypeCatalog>();
            foreach (RoadType type in StandardRoadTypes.All.Append(wide))
            {
                var asset = ScriptableObject.CreateInstance<RoadTypeAsset>();
                asset.Type = type;
                catalog.Types.Add(asset);
            }

            return catalog;

            void Add(BandKind kind, double width, LaneDirection direction) =>
                wide.Ground.Bands.Add(new SectionBand { Kind = kind, Width = width, Direction = direction });
        }

        private void Open()
        {
            RightClick(Vector3.zero);
            Run("設備を変える");
            Refresh();
        }

        private void RightClick(Vector3 place)
        {
            _shown = null;
            Input.RightClick(place);
            Assert.That(_shown, Is.Not.Null, "メニューが出ない");
        }

        private void Run(string path) => _shown.Single(item => item.Path == path).Run();

        private string[] ButtonItems() =>
            _shown.Where(item => item.Path.StartsWith("押しボタン")).Select(item => item.Path).ToArray();

        /// <summary>欄を作り直して、今の様子を出す。</summary>
        private void Refresh()
        {
            _panel?.RemoveFromHierarchy();
            _panel = JunctionPanel.Create(() => RoadDrawingTool.Active);
            Input.View.rootVisualElement.Add(_panel);
        }

        /// <summary>入力を決める。Enterを押したときと同じ。</summary>
        private void Enter(string name, string text) => Text(name).value = text;

        /// <summary>文字を打つだけで、まだ決めない。</summary>
        private void Type(string name, string text) =>
            ((INotifyValueChanged<string>)Text(name).Q<TextElement>(className: "unity-text-element--inner-input-field-component"))
                .SetValueWithoutNotify(text);

        private string Typed(string name) => Text(name).text;

        private TextField Text(string name) => _panel.Q<TextField>(name);

        private string Hint(string name) => Text(name).textEdition.placeholder;

        private PopupField<T> Choice<T>(string name) => _panel.Q<PopupField<T>>(name);

        private Junction Junction() => Component.Index.JunctionAt(Component.Network.Crossings
            .OrderBy(crossing => crossing.Position.Plan.Length).First().Id);
    }
}
