using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace RoadGenerator.Core.Tests
{
    public class RoadTypeCheckerTests
    {
        private RoadSection _section;

        [SetUp]
        public void SetUp() => _section = StandardRoadTypes.All[1].Ground;

        [Test]
        public void StandardTypes_HaveNoNotes() =>
            Assert.That(StandardRoadTypes.All.SelectMany(type => RoadTypeChecker.Check(type.Ground)), Is.Empty);

        [TestCase(0, 1.5, RoadTypeNoteKind.SidewalkWidth, 2)]
        [TestCase(1, 0.3, RoadTypeNoteKind.ShoulderWidth, 0.5)]
        [TestCase(2, 2.5, RoadTypeNoteKind.LaneWidth, 2.75)]
        public void NarrowBand_IsNoted(int index, double width, RoadTypeNoteKind kind, double limit)
        {
            _section.Bands[index].Width = width;
            RoadTypeNote note = RoadTypeChecker.Check(_section).Single();

            Assert.That(note.Kind, Is.EqualTo(kind));
            Assert.That(note.BandIndex, Is.EqualTo(index));
            Assert.That(note.Actual, Is.EqualTo(width));
            Assert.That(note.Limit, Is.EqualTo(limit));
        }

        [TestCase(2, RoadSide.Both, RoadForm.Ground, 0, 5)]
        [TestCase(2, RoadSide.Right, RoadForm.Auto, 5)]
        [TestCase(2, RoadSide.Both, RoadForm.Bridge)]
        [TestCase(2, RoadSide.Both, RoadForm.Tunnel)]
        [TestCase(3.5, RoadSide.Both, RoadForm.Ground)]
        public void Trees_NeedAWideSidewalk(double width, RoadSide side, RoadForm form, params int[] bands)
        {
            RoadType type = TestRoads.Type("city-two-lane");
            type.Ground.Bands[0].Width = type.Ground.Bands[5].Width = width;
            Assert.That(RoadTypeChecker.Check(type, form), Is.Empty);

            type.StreetTree.IsOn = true;
            type.StreetTree.Side = side;
            RoadTypeNote[] notes = RoadTypeChecker.Check(type, form).ToArray();

            Assert.That(notes.Select(note => note.BandIndex), Is.EqualTo(bands));
            Assert.That(notes.Select(note => note.Kind), Is.All.EqualTo(RoadTypeNoteKind.SidewalkForTrees));
            Assert.That(notes.Select(note => (note.Actual, note.Limit)), Is.All.EqualTo((width, 3.5)));
        }

        [Test]
        public void TypeNotes_StartWithTheSection()
        {
            RoadType type = TestRoads.Type("rural-two-lane");
            type.StreetTree.IsOn = true;
            type.Ground.Bands[1].Width = 2.5;

            Assert.That(
                RoadTypeChecker.Check(type, RoadForm.Ground).Single().Kind, Is.EqualTo(RoadTypeNoteKind.LaneWidth));
        }

        [Test]
        public void SharedLane_NeedsMoreWidth()
        {
            RoadSection section = StandardRoadTypes.All[2].Ground;
            section.Bands[0].Width = 2.8;

            Assert.That(RoadTypeChecker.Check(section).Single().Limit, Is.EqualTo(3));
        }

        [Test]
        public void LowKerb_IsNotedOnlyWithASidewalk()
        {
            _section.KerbHeight = 0.1;
            RoadTypeNote note = RoadTypeChecker.Check(_section).Single();
            Assert.That(note.Kind, Is.EqualTo(RoadTypeNoteKind.KerbHeight));
            Assert.That(note.BandIndex, Is.EqualTo(-1));
            Assert.That(note.Limit, Is.EqualTo(0.15));

            _section.Bands.RemoveAll(band => band.Kind == BandKind.Sidewalk);
            Assert.That(RoadTypeChecker.Check(_section), Is.Empty);
        }

        [TestCase(BandKind.Sidewalk)]
        [TestCase(BandKind.Gutter)]
        public void BandBetweenLanes_IsNoted(BandKind kind)
        {
            _section.Bands.Insert(3, new SectionBand { Kind = kind, Width = 2 });
            IReadOnlyList<RoadTypeNote> notes = RoadTypeChecker.Check(_section);

            Assert.That(notes.Single().Kind, Is.EqualTo(RoadTypeNoteKind.BetweenLanes));
            Assert.That(notes.Single().BandIndex, Is.EqualTo(3));
        }
    }
}
