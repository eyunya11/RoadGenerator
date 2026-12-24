using System.Linq;
using NUnit.Framework;

namespace RoadGenerator.Core.Tests
{
    public class StandardRoadTypesTests
    {
        [TestCase("city-avenue", "都会の大通り", 60, 22.5, 0, 2, 2)]
        [TestCase("city-two-lane", "街の2車線", 40, 11, 1, 0, 2)]
        [TestCase("residential", "住宅街の道", 20, 4, 0, 0, 0)]
        [TestCase("rural-two-lane", "田舎の2車線", 50, 7, 1, 0, 2)]
        [TestCase("rural-narrow", "田舎の細い道", 20, 3, 0, 0, 0)]
        public void Types_MatchTheDesign(
            string id, string name, int speed, double width, int center, int lane, int outer)
        {
            RoadType type = new RoadTypeLibrary(StandardRoadTypes.All).Find(id);
            SectionLayout layout = SectionLayout.Build(type.SectionFor(RoadForm.Auto), true);

            Assert.That(type.Name, Is.EqualTo(name));
            Assert.That(type.DesignSpeed, Is.EqualTo(speed));
            Assert.That(type.IsValid, Is.True);
            Assert.That(layout.LeftWidth, Is.EqualTo(width / 2).Within(1e-9));
            Assert.That(layout.RightWidth, Is.EqualTo(width / 2).Within(1e-9));
            Assert.That(layout.Lines.Count(l => l.Role == LineRole.Center), Is.EqualTo(center));
            Assert.That(layout.Lines.Count(l => l.Role == LineRole.Lane), Is.EqualTo(lane));
            Assert.That(layout.Lines.Count(l => l.Role == LineRole.Outer), Is.EqualTo(outer));
        }

        [Test]
        public void TrafficKeepsLeft()
        {
            RoadType type = StandardRoadTypes.All.Single(t => t.Id == "city-two-lane");
            SectionBand[] lanes = type.Ground.Bands.Where(b => b.Kind == BandKind.Lane).ToArray();

            Assert.That(lanes[0].Direction, Is.EqualTo(LaneDirection.Forward));
            Assert.That(lanes[1].Direction, Is.EqualTo(LaneDirection.Backward));
        }

        [Test]
        public void All_ReturnsFreshCopies()
        {
            StandardRoadTypes.All[0].Ground.Bands.Clear();

            Assert.That(StandardRoadTypes.All[0].Ground.Bands, Is.Not.Empty);
        }

        [Test]
        public void Missing_IsAFourMetreLane()
        {
            SectionLayout layout = SectionLayout.Build(StandardRoadTypes.Missing.Ground, true);

            Assert.That(StandardRoadTypes.Missing.Id, Is.Empty);
            Assert.That(layout.LeftWidth + layout.RightWidth, Is.EqualTo(4).Within(1e-9));
        }

        [Test]
        public void SectionFor_FallsBackToGround()
        {
            var type = new RoadType();
            Assert.That(type.SectionFor(RoadForm.Bridge), Is.SameAs(type.Ground));

            type.HasBridge = true;
            Assert.That(type.SectionFor(RoadForm.Bridge), Is.SameAs(type.Bridge));
            Assert.That(type.SectionFor(RoadForm.Tunnel), Is.SameAs(type.Ground));
        }

        [TestCase(0)]
        [TestCase(-1)]
        [TestCase(double.NaN)]
        public void IsValid_RejectsBadWidths(double width)
        {
            RoadType type = StandardRoadTypes.All[0];
            type.Ground.Bands[2].Width = width;

            Assert.That(type.IsValid, Is.False);
        }

        [Test]
        public void IsValid_NeedsALaneAndASupportedSpeed()
        {
            RoadType noLane = StandardRoadTypes.All[0];
            noLane.Ground.Bands.RemoveAll(b => b.Kind == BandKind.Lane);
            RoadType badSpeed = StandardRoadTypes.All[0];
            badSpeed.DesignSpeed = 45;

            Assert.That(noLane.IsValid, Is.False);
            Assert.That(badSpeed.IsValid, Is.False);
        }
    }
}
