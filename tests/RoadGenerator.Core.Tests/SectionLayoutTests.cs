using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace RoadGenerator.Core.Tests
{
    public class SectionLayoutTests
    {
        private const double Tolerance = 1e-9;

        [Test]
        public void Carriageway_StaysCentred_WithASidewalkOnOneSide()
        {
            SectionLayout layout = SectionLayout.Build(
                Section(Band(BandKind.Sidewalk, 3), Shoulder(), Forward(3), Backward(3), Shoulder()), false);

            Assert.That(layout.LeftWidth, Is.EqualTo(6.5).Within(Tolerance));
            Assert.That(layout.RightWidth, Is.EqualTo(3.5).Within(Tolerance));
        }

        [Test]
        public void Gutter_DoesNotMoveTheCarriageway()
        {
            SectionLayout layout = SectionLayout.Build(
                Section(Band(BandKind.Gutter, 0.5), Shoulder(), Forward(3), Backward(3), Shoulder()), false);

            Assert.That(layout.LeftWidth, Is.EqualTo(4).Within(Tolerance));
            Assert.That(layout.Lines.Single(l => l.Role == LineRole.Center).Offset, Is.EqualTo(0).Within(Tolerance));
        }

        [Test]
        public void CenterLine_DependsOnTheWidthAndLaneCount()
        {
            Assert.That(CenterLines(Section(Forward(2.7), Backward(2.7))), Is.Empty);
            Assert.That(CenterLines(Section(Forward(2.75), Backward(2.75))).Single().Style, Is.EqualTo(LineStyle.Dashed));
            Assert.That(
                CenterLines(Section(Forward(3), Forward(3), Backward(3), Backward(3))).Single().Style,
                Is.EqualTo(LineStyle.Solid));
        }

        [Test]
        public void Lines_SitOnTheBoundaries()
        {
            IReadOnlyList<SectionLine> lines = SectionLayout.Build(CityTwoLane(), true).Lines;

            Assert.That(lines.Select(l => l.Offset), Is.EqualTo(new[] { 3.0, 0.0, -3.0 }).Within(Tolerance));
            Assert.That(lines.Select(l => l.Color), Is.All.EqualTo(LineColor.White));
        }

        [Test]
        public void ExplicitLine_ReplacesOnlyThatLine()
        {
            RoadSection section = CityTwoLane();
            section.Bands[2].RightLine = LineStyle.Solid;
            section.Bands[2].RightLineColor = LineColor.Orange;
            IReadOnlyList<SectionLine> lines = SectionLayout.Build(section, true).Lines;

            Assert.That(lines[1].Style, Is.EqualTo(LineStyle.Solid));
            Assert.That(lines[1].Color, Is.EqualTo(LineColor.Orange));
            Assert.That(lines[0].Color, Is.EqualTo(LineColor.White));

            section.Bands[2].RightLine = LineStyle.None;
            Assert.That(CenterLines(section), Is.Empty);
        }

        [Test]
        public void Strips_ShareTheirEdges([Values] bool crown)
        {
            foreach (RoadType type in StandardRoadTypes.All)
            {
                IReadOnlyList<SectionStrip> strips = SectionLayout.Build(type.Ground, crown).Strips;
                for (int i = 1; i < strips.Count; i++)
                {
                    Assert.That(strips[i].LeftOffset, Is.EqualTo(strips[i - 1].RightOffset), type.Name);
                    Assert.That(strips[i].LeftHeight, Is.EqualTo(strips[i - 1].RightHeight), type.Name);
                    Assert.That(strips[i].LeftOffset, Is.GreaterThanOrEqualTo(strips[i].RightOffset), type.Name);
                }
            }
        }

        [Test]
        public void Heights_FollowTheCrownAndKerb()
        {
            SectionLayout layout = SectionLayout.Build(CityTwoLane(), true);

            Assert.That(Surface(layout, 0.5).RightHeight, Is.LessThan(0));
            Assert.That(layout.Strips.Any(s => s.LeftOffset == 0 && s.LeftHeight == 0), Is.True);
            SectionStrip kerb = Surface(layout, 3.6);
            SectionStrip sidewalk = Surface(layout, 5);
            Assert.That(Surface(layout, 3.4).LeftHeight, Is.EqualTo(-0.07).Within(Tolerance));
            Assert.That(kerb.Surface, Is.EqualTo(SurfaceKind.Kerb));
            Assert.That(kerb.LeftOffset, Is.EqualTo(3.65).Within(Tolerance));
            Assert.That(kerb.RightOffset, Is.EqualTo(3.5).Within(Tolerance));
            Assert.That(kerb.LeftHeight, Is.EqualTo(0.08).Within(Tolerance));
            Assert.That(kerb.RightHeight, Is.EqualTo(0.08).Within(Tolerance));
            Assert.That(sidewalk.Surface, Is.EqualTo(SurfaceKind.Sidewalk));
            Assert.That(sidewalk.LeftOffset, Is.EqualTo(5.5).Within(Tolerance));
            Assert.That(sidewalk.LeftHeight, Is.EqualTo(-0.02).Within(Tolerance));
        }

        [Test]
        public void Median_HasKerbsInsideItsWidth()
        {
            SectionLayout layout = SectionLayout.Build(StandardRoadTypes.All[0].Ground, true);

            Assert.That(Surface(layout, 0).Surface, Is.EqualTo(SurfaceKind.Median));
            Assert.That(Surface(layout, 0).LeftOffset, Is.EqualTo(0.6).Within(Tolerance));
            Assert.That(Surface(layout, 0).LeftHeight, Is.EqualTo(0.15).Within(Tolerance));
            Assert.That(Surface(layout, 0.7).Surface, Is.EqualTo(SurfaceKind.Kerb));
            Assert.That(Surface(layout, 0.8).Surface, Is.EqualTo(SurfaceKind.Asphalt));
        }

        [Test]
        public void BandEdges_RunFromLeftToRight()
        {
            Assert.That(
                SectionLayout.Build(CityTwoLane(), true).BandEdges,
                Is.EqualTo(new[] { 5.5, 3.5, 3, 0, -3, -3.5, -5.5 }).Within(Tolerance));
        }

        private static SectionStrip Surface(SectionLayout layout, double offset) =>
            layout.Strips.First(s => s.LeftOffset > s.RightOffset && s.LeftOffset >= offset && s.RightOffset <= offset);

        private static IEnumerable<SectionLine> CenterLines(RoadSection section) =>
            SectionLayout.Build(section, true).Lines.Where(l => l.Role == LineRole.Center);

        private static RoadSection CityTwoLane() => StandardRoadTypes.All[1].Ground;

        private static RoadSection Section(params SectionBand[] bands) =>
            new RoadSection { Bands = bands.ToList() };

        private static SectionBand Band(BandKind kind, double width) => new SectionBand { Kind = kind, Width = width };

        private static SectionBand Shoulder() => Band(BandKind.Shoulder, 0.5);

        private static SectionBand Forward(double width) => Band(BandKind.Lane, width);

        private static SectionBand Backward(double width) =>
            new SectionBand { Kind = BandKind.Lane, Width = width, Direction = LaneDirection.Backward };
    }
}
