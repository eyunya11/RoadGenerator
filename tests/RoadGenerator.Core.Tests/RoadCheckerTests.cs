using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace RoadGenerator.Core.Tests
{
    public class RoadCheckerTests
    {
        [Test]
        public void SmallRadius_IsReported()
        {
            RoadType type = TestRoads.Type("city-two-lane");
            RoadShape shape = Corner(type, 100, 30);
            RoadWarning warning = RoadChecker.Check(shape, type).Single();

            Assert.That(warning.Kind, Is.EqualTo(RoadWarningKind.SmallRadius));
            Assert.That(warning.Value, Is.EqualTo(30).Within(1e-6));
            Assert.That(warning.Limit, Is.EqualTo(60));
            Assert.That(warning.Distance, Is.EqualTo(shape.Plan.Corners[0].MiddleDistance));
        }

        [Test]
        public void LimitRadius_IsAllowed()
        {
            RoadType type = TestRoads.Type("city-two-lane");

            Assert.That(RoadChecker.Check(Corner(type, 100, 60), type), Is.Empty);
        }

        [TestCase(10)]
        [TestCase(-10)]
        public void SteepGrade_IsReported(double height)
        {
            RoadType type = TestRoads.Type("residential");
            RoadWarning warning = RoadChecker.Check(Slope(type, height), type).Single();

            Assert.That(warning.Kind, Is.EqualTo(RoadWarningKind.SteepGrade));
            Assert.That(warning.Value, Is.EqualTo(0.1).Within(1e-9));
            Assert.That(warning.Limit, Is.EqualTo(0.09));
        }

        [Test]
        public void LimitGrade_IsAllowed()
        {
            RoadType type = TestRoads.Type("residential");

            Assert.That(RoadChecker.Check(Slope(type, 9), type), Is.Empty);
        }

        [Test]
        public void ChangedCorners_ReportBothReasons()
        {
            RoadType type = TestRoads.Type("city-two-lane");
            RoadWarning widened = Find(Corner(type, 100, 1), RoadWarningKind.Widened);
            RoadWarning shortened = Find(Corner(type, 40, 50), RoadWarningKind.Shortened);
            RoadWarning pinched = Find(Corner(type, 3, 1), RoadWarningKind.Pinched);

            Assert.That((widened.Value, widened.Limit), Is.EqualTo((6.0, 1.0)).Within(1e-6));
            Assert.That((shortened.Value, shortened.Limit), Is.EqualTo((40.0, 50.0)).Within(1e-6));
            Assert.That((pinched.Value, pinched.Limit), Is.EqualTo((3.0, 6.0)).Within(1e-6));

            RoadWarning Find(RoadShape shape, RoadWarningKind kind)
            {
                IReadOnlyList<RoadWarning> warnings = RoadChecker.Check(shape, type);
                Assert.That(warnings.Select(w => w.Kind), Is.EquivalentTo(new[] { kind, RoadWarningKind.SmallRadius }));
                return warnings.Single(w => w.Kind == kind);
            }
        }

        [Test]
        public void FoldedRoad_IsReported()
        {
            RoadType type = TestRoads.Type("residential");
            RoadShape shape = TestRoads.Shape(
                type, new Vec3(0, 0, 0), new Vec3(3000, 0, 0), new Vec3(0, 0, 0));
            RoadWarning warning = RoadChecker.Check(shape, type).Single();

            Assert.That(warning.Kind, Is.EqualTo(RoadWarningKind.Folded));
            Assert.That(warning.Value, Is.EqualTo(System.Math.PI).Within(1e-9));
        }

        [Test]
        public void Warnings_AreInOrder()
        {
            RoadType type = TestRoads.Type("city-avenue");
            IReadOnlyList<RoadWarning> warnings = RoadChecker.Check(
                TestRoads.Shape(
                    type, new Vec3(0, 0, 0), new Vec3(60, 0, 0), new Vec3(60, 0, 60), new Vec3(300, 40, 60)),
                type);

            Assert.That(warnings, Has.Count.GreaterThanOrEqualTo(3));
            Assert.That(warnings.Select(w => w.Distance), Is.Ordered);
        }

        [Test]
        public void MissingType_UsesTheReplacement()
        {
            Assert.That(RoadChecker.Check(TestRoads.Straight(TestRoads.Type("residential")), null), Is.Empty);
        }

        private static RoadShape Slope(RoadType type, double height) =>
            TestRoads.Shape(type, new Vec3(0, 0, 0), new Vec3(100, height, 0));

        private static RoadShape Corner(RoadType type, double leg, double radius) => TestRoads.Shape(
            type, new Vec3(0, 0, 0),
            new[] { new RoadCorner { Position = new Vec3(leg, 0, 0), Mode = CornerMode.Fixed, Radius = radius } },
            new Vec3(leg, 0, leg));
    }
}
