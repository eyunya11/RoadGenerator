using System;
using System.Collections;
using System.Linq;
using NUnit.Framework;
using RoadGenerator.Core;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace RoadGenerator.UnityEditorTools.Tests
{
    public class SectionDiagramTests
    {
        private EditorWindow _window;
        private SectionDiagram _diagram;

        [SetUp]
        public void SetUp()
        {
            _window = ScriptableObject.CreateInstance<EditorWindow>();
            _window.Show();
            _diagram = new SectionDiagram { style = { width = 400, flexShrink = 0 } };
            _window.rootVisualElement.Add(_diagram);
        }

        [TearDown]
        public void TearDown() => _window.Close();

        [UnityTest]
        public IEnumerator BandAt_FollowsTheWidths()
        {
            RoadSection section = StandardRoadTypes.All[1].Ground;
            _diagram.Show(section, 0);
            yield return Layout();
            float middle = _diagram.contentRect.width / 2;

            Assert.That(_diagram.BandAt(0), Is.EqualTo(-1));
            Assert.That(_diagram.BandAt(SectionDiagram.Margin + 2), Is.EqualTo(0));
            Assert.That(_diagram.BandAt(middle - 5), Is.EqualTo(2));
            Assert.That(_diagram.BandAt(middle + 5), Is.EqualTo(3));
            Assert.That(_diagram.BandAt(400 - SectionDiagram.Margin - 2), Is.EqualTo(5));
            Assert.That(_diagram.BandAt(400), Is.EqualTo(-1));

            // 右の歩道をなくすと、車道が図の右端まで来る。
            section.Bands.RemoveAt(5);
            _diagram.Show(section, 0);
            Assert.That(_diagram.BandAt(400 - SectionDiagram.Margin - 2), Is.EqualTo(4));
            Assert.That(_diagram.BandAt(SectionDiagram.Margin + 2), Is.EqualTo(0));
        }

        [UnityTest]
        public IEnumerator Click_TellsTheBand()
        {
            _diagram.Show(StandardRoadTypes.All[1].Ground, 0);
            yield return Layout();
            int clicked = -1;
            _diagram.BandClicked += band => clicked = band;
            Vector2 point = _diagram.LocalToWorld(new Vector2(_diagram.contentRect.width / 2 + 5, 20));
            using (var press = PointerDownEvent.GetPooled(
                new Event { type = EventType.MouseDown, button = 0, mousePosition = point }))
            {
                press.target = _diagram;
                _diagram.SendEvent(press);
            }

            Assert.That(clicked, Is.EqualTo(3));
        }

        [UnityTest]
        public IEnumerator Draws_AnySection()
        {
            RoadSection gutter = StandardRoadTypes.All[1].Ground;
            SectionEditing.SetKind(gutter, 1, BandKind.Gutter);
            gutter.KerbHeight = 1;
            foreach (RoadSection section in
                StandardRoadTypes.All.Select(type => type.Ground).Append(gutter).Append(new RoadSection()))
            {
                _diagram.Show(section, 0);
                yield return Layout();
            }

            Assert.That(_diagram.contentRect.height, Is.GreaterThan(100));
            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void EveryChoice_HasItsOwnName()
        {
            AssertNames<BandKind>(RoadTypeText.Band);
            AssertNames<LaneDirection>(RoadTypeText.Direction);
            AssertNames<LineStyle>(RoadTypeText.Line);
            AssertNames<LineColor>(RoadTypeText.Color);
        }

        [Test]
        public void Notes_ShowTheNumbersAndTheSource()
        {
            RoadType type = StandardRoadTypes.All[1];
            type.StreetTree.IsOn = true;
            type.StreetTree.Side = RoadSide.Left;
            RoadSection section = type.Ground;
            section.Bands[0].Width = 1.5;
            section.Bands[1].Width = 0.3;
            section.Bands[2].Width = 2.5;
            section.KerbHeight = 0.1;
            section.Bands.Insert(3, new SectionBand { Kind = BandKind.Gutter, Width = 0.5 });
            RoadTypeNote[] notes = RoadTypeChecker.Check(type, RoadForm.Ground).ToArray();
            string[] texts = notes.Select(RoadTypeText.Note).ToArray();

            Assert.That(
                notes.Select(note => note.Kind), Is.EquivalentTo(Enum.GetValues(typeof(RoadTypeNoteKind))));
            Assert.That(texts[0], Is.EqualTo("左から1番目: 歩道の幅 1.50 m は、目安の 2.00 m より狭い（道路構造令11条）"));
            Assert.That(texts, Is.Unique);
            Assert.That(texts, Has.None.Empty);
        }

        private static void AssertNames<T>(Func<T, string> nameOf)
        {
            string[] names = Enum.GetValues(typeof(T)).Cast<T>().Select(nameOf).ToArray();
            Assert.That(names, Is.Unique);
            Assert.That(names, Has.None.Empty);
        }

        private IEnumerator Layout()
        {
            _window.Repaint();
            yield return null;
            yield return null;
        }
    }
}
