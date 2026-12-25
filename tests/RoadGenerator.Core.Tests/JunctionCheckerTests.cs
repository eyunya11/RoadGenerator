using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace RoadGenerator.Core.Tests
{
    public class JunctionCheckerTests : JunctionFixture
    {
        [Test]
        public void UsualJunctions_AreNotWarnedAbout()
        {
            AddThrough(Avenue, 0);
            Add(City, (-100, 0.8, 0), (100, 0.8, 0));
            Add(Residential, (0, 0, 50), (60, 0, 50));
            Assert.That(CheckAll(), Is.Empty);
        }

        [TestCase(4, false)]
        [TestCase(5, true)]
        [TestCase(6, true)]
        public void ManyMouths(int count, bool isWarned)
        {
            AddEnds(Enumerable.Range(0, count).Select(i => (Residential, i * 360.0 / count)).ToArray());
            PlacedWarning[] warnings = Find(RoadWarningKind.ManyMouths);
            Assert.That(warnings, Has.Length.EqualTo(isWarned ? 1 : 0));
            if (isWarned)
            {
                Assert.That(warnings[0].Warning.Value, Is.EqualTo(count));
                Assert.That(warnings[0].Warning.Limit, Is.EqualTo(4));
                AssertNear(warnings[0].Position, new Vec3(0, 0, 0));
            }
        }

        [TestCase(61, false)]
        [TestCase(59, true)]
        [TestCase(20, true)]
        [TestCase(121, true)]
        public void SharpCrossing(double degrees, bool isWarned)
        {
            AddThrough(City, 0);
            AddThrough(City, degrees);
            PlacedWarning[] warnings = Find(RoadWarningKind.SharpCrossing);
            Assert.That(warnings, Has.Length.EqualTo(isWarned ? 1 : 0));
            if (isWarned)
            {
                double angle = Math.Min(degrees, 180 - degrees);
                Assert.That(warnings[0].Warning.Value, Is.EqualTo(angle * Math.PI / 180).Within(1e-3));
                Assert.That(warnings[0].Warning.Limit, Is.EqualTo(Math.PI / 3).Within(1e-9));
                AssertNear(warnings[0].Position, new Vec3(0, 0, 0), 1e-3);
            }
        }

        [Test]
        public void StaggeredSideRoads_AreNotSharp()
        {
            AddThrough(City, 0);
            Add(Residential, (0, 0, 0), (60, 0, 0));
            Add(Residential, (0, 0, 9), (-60, 0, 9));
            Assert.That(FindAll(), Has.Count.EqualTo(1));
            Assert.That(Find(RoadWarningKind.SharpCrossing), Is.Empty);
        }

        [TestCase(16, false)]
        [TestCase(14, true)]
        public void TooSharpCrossing(double degrees, bool isWarned)
        {
            AddThrough(City, 0);
            AddThrough(City, degrees);
            PlacedWarning[] warnings = Find(RoadWarningKind.TooSharpCrossing);
            Assert.That(warnings, Has.Length.EqualTo(isWarned ? 1 : 0));
            Assert.That(FindAll(), Has.Count.EqualTo(isWarned ? 0 : 1));
            if (isWarned)
            {
                AssertNear(warnings[0].Position, new Vec3(0, 0, 0), 1e-3);
                Editor.SetCrossingIgnored(Network.Crossings.Single().Id, true);
                Assert.That(CheckAll(), Is.Empty);
            }
        }

        [TestCase(2.4, false)]
        [TestCase(2.6, true)]
        [TestCase(-2.6, true)]
        public void SteepJunction(double percent, bool isWarned)
        {
            Add(Avenue, (0, -percent, -100), (0, percent, 100));
            AddThrough(Residential, 90);
            PlacedWarning[] warnings = Find(RoadWarningKind.SteepJunction);
            Assert.That(warnings, Has.Length.EqualTo(isWarned ? 1 : 0));
            if (isWarned)
            {
                Assert.That(warnings[0].Warning.Value, Is.EqualTo(0.026).Within(1e-6));
                Assert.That(warnings[0].Warning.Limit, Is.EqualTo(0.025));
                AssertNear(warnings[0].Position, new Vec3(0, 0, 0), 1e-3);
            }
        }

        [TestCase(4.6, false)]
        [TestCase(4.4, true)]
        public void LowClearance(double room, bool isWarned)
        {
            AddThrough(City, 0);
            Add(City, (-100, room + 0.3, 0), (100, room + 0.3, 0));
            PlacedWarning[] warnings = Find(RoadWarningKind.LowClearance);
            Assert.That(warnings, Has.Length.EqualTo(isWarned ? 1 : 0));
            if (isWarned)
            {
                Assert.That(warnings[0].Warning.Value, Is.EqualTo(room).Within(1e-6));
                Assert.That(warnings[0].Warning.Limit, Is.EqualTo(4.5));
                Assert.That(warnings[0].Position.Plan.Length, Is.LessThan(1e-3));
                Editor.SetCrossingIgnored(Network.Crossings.Single().Id, true);
                Assert.That(CheckAll(), Is.Empty);
            }
        }

        [Test]
        public void ShortCorner_IsShownAtTheCorner()
        {
            AddThrough(City, 0);
            Add(City, (0, 0, 0), (5, 0, 0));
            Junction junction = FindOne();
            Vec2[] corners = junction.Corners.Where(corner => corner.IsShortened)
                .Select(corner => corner.Position).ToArray();
            Assert.That(corners, Is.Not.Empty);
            Assert.That(
                Find(RoadWarningKind.ShortCorner).Select(warning => warning.Position.Plan), Is.EquivalentTo(corners));
        }

        [TestCase(0.009, false)]
        [TestCase(0.12, true)]
        public void HeightMismatch(double gap, bool isWarned)
        {
            AddThrough(Avenue, 0);
            AddThrough(City, 90);
            Network.Crossings.Single().Position += new Vec3(0, gap, 0);
            PlacedWarning[] warnings = Find(RoadWarningKind.HeightMismatch);
            Assert.That(warnings, Has.Length.EqualTo(isWarned ? 1 : 0));
            if (isWarned)
            {
                Assert.That(warnings[0].Warning.Value, Is.EqualTo(gap).Within(1e-6));
            }
        }

        [TestCase(12, true)]
        [TestCase(14, false)]
        public void NoRoomForEquipment(double length, bool isWarned)
        {
            AddThrough(City, 0);
            Add(City, (-100, 0, 0), (length, 0, 0));
            PlacedWarning[] warnings = Find(RoadWarningKind.NoRoomForEquipment);
            Assert.That(warnings, Has.Length.EqualTo(isWarned ? 1 : 0));
            if (isWarned)
            {
                Assert.That(warnings[0].Position.X, Is.InRange(6, 12));
            }
        }

        [Test]
        public void OnlyTheGivenRoads_AreChecked()
        {
            AddThrough(City, 0);
            int crossing = AddThrough(City, 40);
            int other = Add(City, (300, 0, 0), (400, 0, 0));
            FindAll();
            Assert.That(JunctionChecker.Check(Index, new[] { other }), Is.Empty);
            Assert.That(JunctionChecker.Check(Index, new[] { crossing, 999 }), Has.Count.EqualTo(1));
        }

        private PlacedWarning[] Find(RoadWarningKind kind) =>
            CheckAll().Where(warning => warning.Warning.Kind == kind).ToArray();

        private IReadOnlyList<PlacedWarning> CheckAll()
        {
            FindAll();
            return JunctionChecker.Check(Index, Network.Roads.Select(road => road.Id));
        }
    }
}
