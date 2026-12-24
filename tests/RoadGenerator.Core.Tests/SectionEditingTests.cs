using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using NUnit.Framework;

namespace RoadGenerator.Core.Tests
{
    public class SectionEditingTests
    {
        private const LaneDirection F = LaneDirection.Forward;
        private const LaneDirection B = LaneDirection.Backward;

        private static readonly JsonSerializerOptions Options = new JsonSerializerOptions { IncludeFields = true };

        private RoadSection _section;

        [SetUp]
        public void SetUp() => _section = CityTwoLane();

        [Test]
        public void Clone_IsIndependent()
        {
            RoadType type = StandardRoadTypes.All[0];
            string before = ToJson(type);
            RoadType copy = type.Clone();
            Assert.That(ToJson(copy), Is.EqualTo(before));

            copy.Name = "写し";
            foreach (RoadSection section in new[] { copy.Ground, copy.Bridge, copy.Tunnel })
            {
                section.KerbHeight = 0.3;
                section.Bands.Add(new SectionBand());
            }

            copy.Ground.Bands[0].Width = 9;
            Assert.That(ToJson(type), Is.EqualTo(before));
        }

        [Test]
        public void Insert_AddsTheSameBandNextToIt()
        {
            _section.Bands[2].RightLine = LineStyle.Solid;
            _section.Bands[2].RightLineColor = LineColor.Orange;

            Assert.That(SectionEditing.Insert(_section, 2), Is.True);

            Assert.That(Widths(_section), Is.EqualTo(new[] { 2, 0.5, 3, 3, 3, 0.5, 2 }));
            Assert.That(Lanes(_section), Is.EqualTo(new[] { F, F, B }));

            // 中央の線は、向きが分かれる境目に残る。
            Assert.That(_section.Bands[2].RightLine, Is.EqualTo(LineStyle.Auto));
            Assert.That(_section.Bands[2].RightLineColor, Is.EqualTo(LineColor.White));
            Assert.That(_section.Bands[3].RightLine, Is.EqualTo(LineStyle.Solid));
            Assert.That(_section.Bands[3].RightLineColor, Is.EqualTo(LineColor.Orange));
            _section.Bands[3].Width = 5;
            Assert.That(_section.Bands[2].Width, Is.EqualTo(3));
        }

        [Test]
        public void RemovingTheAddedBand_KeepsTheLine()
        {
            _section.Bands[2].RightLine = LineStyle.Solid;
            _section.Bands[2].RightLineColor = LineColor.Orange;
            foreach (int removed in new[] { 3, 2 })
            {
                SectionEditing.Insert(_section, 2);
                SectionEditing.Remove(_section, removed);
                Assert.That(_section.Bands[2].RightLine, Is.EqualTo(LineStyle.Solid), $"{removed}");
                Assert.That(_section.Bands[2].RightLineColor, Is.EqualTo(LineColor.Orange), $"{removed}");
            }
        }

        [Test]
        public void SectionWithoutLanes_CanGetOne()
        {
            _section.Bands.RemoveAll(band => band.Kind == BandKind.Lane);
            Assert.That(SectionEditing.SetKind(_section, 0, BandKind.Lane), Is.True);
            Assert.That(_section.Bands[0].Direction, Is.EqualTo(LaneDirection.Both));
        }

        [Test]
        public void Remove_TakesTheBandAway()
        {
            Assert.That(SectionEditing.Remove(_section, 0), Is.True);
            Assert.That(Widths(_section).Sum(), Is.EqualTo(9));
        }

        [Test]
        public void TheLastLane_Stays()
        {
            RoadSection section = Section(Band(BandKind.Sidewalk, 2), Lane(LaneDirection.Both, 4));
            string before = ToJson(section);

            Assert.That(SectionEditing.Remove(section, 1), Is.False);
            Assert.That(SectionEditing.SetKind(section, 1, BandKind.Sidewalk), Is.False);
            Assert.That(ToJson(section), Is.EqualTo(before));
            Assert.That(SectionEditing.SetKind(section, 1, BandKind.Lane), Is.True);
            Assert.That(ToJson(section), Is.EqualTo(before));
        }

        [TestCase(BandKind.Lane, 3)]
        [TestCase(BandKind.Shoulder, 0.5)]
        [TestCase(BandKind.Median, 1.5)]
        [TestCase(BandKind.Sidewalk, 2)]
        [TestCase(BandKind.Gutter, 0.5)]
        public void SetKind_UsesTheUsualWidth(BandKind kind, double width)
        {
            RoadSection section = Section(Band(kind == BandKind.Shoulder ? BandKind.Gutter : BandKind.Shoulder, 9), Lane(F));

            Assert.That(SectionEditing.SetKind(section, 0, kind), Is.True);
            Assert.That(section.Bands[0].Kind, Is.EqualTo(kind));
            Assert.That(section.Bands[0].Width, Is.EqualTo(width));
        }

        [Test]
        public void NewLane_GoesTheSameWayAsTheNearestLane()
        {
            SectionEditing.SetKind(_section, 1, BandKind.Lane);
            SectionEditing.SetKind(_section, 4, BandKind.Lane);

            Assert.That(Lanes(_section), Is.EqualTo(new[] { F, F, B, B }));
        }

        [Test]
        public void Move_ChangesOnlyTheOrder()
        {
            string before = ToJson(_section);
            Assert.That(SectionEditing.Move(_section, 0, -1), Is.False);
            Assert.That(SectionEditing.Move(_section, 5, 6), Is.False);
            Assert.That(ToJson(_section), Is.EqualTo(before));

            Assert.That(SectionEditing.Move(_section, 0, 1), Is.True);
            Assert.That(Widths(_section), Is.EqualTo(new[] { 0.5, 2, 3, 3, 0.5, 2 }));
            SectionEditing.Move(_section, 1, 0);
            Assert.That(ToJson(_section), Is.EqualTo(before));
        }

        [Test]
        public void Reversed_SwapsSidesAndLines()
        {
            for (int i = 0; i < _section.Bands.Count; i++)
            {
                _section.Bands[i].Width = i + 1;
                _section.Bands[i].RightLine = (LineStyle)(i % 4);
                _section.Bands[i].RightLineColor = (LineColor)(i % 2);
            }

            RoadSection reversed = _section.Reversed();

            Assert.That(Widths(reversed), Is.EqualTo(new[] { 6, 5, 4, 3, 2, 1 }));
            Assert.That(Lanes(reversed), Is.EqualTo(new[] { F, B }));
            Assert.That(
                reversed.Bands.Take(5).Select(band => band.RightLine),
                Is.EqualTo(_section.Bands.Take(5).Select(band => band.RightLine).Reverse()));
            Assert.That(ToJson(reversed.Reversed()), Is.EqualTo(ToJson(_section)));
        }

        [Test]
        public void Mirror_AvenueKeepsTheMedian()
        {
            RoadSection section = StandardRoadTypes.All[0].Ground;
            section.Bands[0].Width = 2;
            section.Bands[1].RightLineColor = LineColor.Orange;
            section.Bands[4].Width = 3;

            SectionEditing.Mirror(section, true);

            Assert.That(Widths(section), Is.EqualTo(new[] { 2, 0.5, 3.25, 3.25, 3, 3.25, 3.25, 0.5, 2 }));
            Assert.That(Lanes(section), Is.EqualTo(new[] { F, F, B, B }));
            Assert.That(section.Bands[6].RightLineColor, Is.EqualTo(LineColor.Orange));
            Assert.That(section.IsSymmetric, Is.True);
        }

        [Test]
        public void Mirror_WorksFromTheRightToo()
        {
            _section.Bands[5].Width = 4;
            _section.Bands.RemoveAt(0);
            _section.Bands[1].RightLineColor = LineColor.Orange;

            SectionEditing.Mirror(_section, false);

            Assert.That(Widths(_section), Is.EqualTo(new[] { 4, 0.5, 3, 3, 0.5, 4 }));
            Assert.That(Lanes(_section), Is.EqualTo(new[] { F, B }));
            Assert.That(_section.Bands[2].RightLineColor, Is.EqualTo(LineColor.Orange));
        }

        [Test]
        public void Mirror_KeepsTheLanes_WhenThereIsNoMiddleLine()
        {
            RoadSection shared = Section(Band(BandKind.Sidewalk, 2), Lane(LaneDirection.Both, 4));
            SectionEditing.Mirror(shared, true);
            Assert.That(Widths(shared), Is.EqualTo(new[] { 2, 4, 2 }));

            RoadSection oneWay = Section(Band(BandKind.Shoulder, 0.5), Lane(F), Lane(F));
            SectionEditing.Mirror(oneWay, true);
            Assert.That(Widths(oneWay), Is.EqualTo(new[] { 0.5, 3, 3, 0.5 }));
            Assert.That(Lanes(oneWay), Is.EqualTo(new[] { F, F }));

            SectionEditing.Mirror(oneWay, false);
            Assert.That(Widths(oneWay), Is.EqualTo(new[] { 0.5, 3, 3, 0.5 }));
        }

        [Test]
        public void Mirror_IgnoresAMedianAtTheEdge()
        {
            RoadSection section = Section(Band(BandKind.Median, 1), Lane(F), Lane(B));
            SectionEditing.Mirror(section, true);

            Assert.That(Widths(section), Is.EqualTo(new[] { 1, 3, 3, 1.0 }));
            Assert.That(section.IsValid, Is.True);
        }

        [Test]
        public void Mirror_UsesTheMiddle_WhenThereAreTwoMedians()
        {
            RoadSection section = Section(
                Lane(F, 4), Band(BandKind.Median, 1), Lane(F), Lane(B), Band(BandKind.Median, 2), Lane(B));
            SectionEditing.Mirror(section, true);

            Assert.That(Widths(section), Is.EqualTo(new[] { 4, 1, 3, 3, 1, 4.0 }));
        }

        [Test]
        public void IsSymmetric_ComparesWhatIsUsed()
        {
            Assert.That(StandardRoadTypes.All.Select(type => type.IsSymmetric), Is.All.True);

            RoadType type = StandardRoadTypes.All[1];
            type.Bridge = Section(Band(BandKind.Sidewalk, 2), Lane(F));
            Assert.That(type.IsSymmetric, Is.True);
            type.HasBridge = true;
            Assert.That(type.IsSymmetric, Is.False);

            Assert.That(Section(Lane(F), Lane(F)).IsSymmetric, Is.False);

            // 線を引けない境目の設定は、見た目に出ない。
            _section.Bands[0].RightLine = LineStyle.Solid;
            _section.Bands[5].RightLine = LineStyle.Solid;
            Assert.That(_section.IsSymmetric, Is.True);
            _section.Bands[1].RightLineColor = LineColor.Orange;
            Assert.That(_section.IsSymmetric, Is.False);
        }

        [Test]
        public void HasLineAfter_IsTrueBesideLanes()
        {
            Assert.That(
                Enumerable.Range(0, 6).Select(_section.HasLineAfter),
                Is.EqualTo(new[] { false, true, true, true, false, false }));
        }

        private static string ToJson(object value) => JsonSerializer.Serialize(value, Options);

        private static double[] Widths(RoadSection section) => section.Bands.Select(band => band.Width).ToArray();

        private static IEnumerable<LaneDirection> Lanes(RoadSection section) =>
            section.Bands.Where(band => band.Kind == BandKind.Lane).Select(band => band.Direction);

        private static RoadSection CityTwoLane() => StandardRoadTypes.All[1].Ground;

        private static RoadSection Section(params SectionBand[] bands) => new RoadSection { Bands = bands.ToList() };

        private static SectionBand Band(BandKind kind, double width) => new SectionBand { Kind = kind, Width = width };

        private static SectionBand Lane(LaneDirection direction, double width = 3) =>
            new SectionBand { Kind = BandKind.Lane, Width = width, Direction = direction };
    }
}
