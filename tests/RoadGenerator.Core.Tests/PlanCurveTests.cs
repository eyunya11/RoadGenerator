using System.Linq;
using NUnit.Framework;

namespace RoadGenerator.Core.Tests
{
    public class PlanCurveTests
    {
        private static readonly PlanCurve Plan = PlanSolver.Solve(
            new Vec2(0, 0),
            new[]
            {
                new RoadCorner { Position = new Vec3(80, 0, 0), Mode = CornerMode.Fixed, Radius = 25 },
                new RoadCorner { Position = new Vec3(110, 0, 90) },
                new RoadCorner { Position = new Vec3(200, 0, 60), Mode = CornerMode.Fixed, Radius = 40 },
            },
            new Vec2(300, 160), 4, 4);

        [Test]
        public void Segments_JoinSmoothly()
        {
            foreach (PlanSegment segment in Plan.Segments.Skip(1))
            {
                PlanPoint before = Plan.PointAt(segment.StartDistance - 1e-10);
                PlanPoint after = Plan.PointAt(segment.StartDistance);

                Assert.That((after.Position - before.Position).Length, Is.LessThan(1e-9));
                Assert.That((after.Direction - before.Direction).Length, Is.LessThan(1e-9));
            }
        }

        [Test]
        public void Offset_KeepsAConstantWidth([Values(3, -3)] double left)
        {
            for (double s = 0; s <= Plan.Length; s += 0.5)
            {
                Assert.That(Plan.Nearest(Plan.PointAt(s).Offset(left)).Gap, Is.EqualTo(3).Within(1e-6), $"{s} m");
            }
        }

        [Test]
        public void Nearest_FindsTheSameDistance()
        {
            for (double s = 0; s <= Plan.Length; s += 0.5)
            {
                PlanNearest nearest = Plan.Nearest(Plan.PointAt(s).Position);

                Assert.That(nearest.Distance, Is.EqualTo(s).Within(1e-6));
                Assert.That(nearest.Gap, Is.LessThan(1e-6));
            }
        }

        [Test]
        public void PointAt_StopsAtBothEnds()
        {
            Assert.That((Plan.PointAt(-1).Position - new Vec2(0, 0)).Length, Is.LessThan(1e-9));
            Assert.That((Plan.PointAt(Plan.Length + 1).Position - new Vec2(300, 160)).Length, Is.LessThan(1e-9));
        }

        [Test]
        public void Curvature_IsPositive_WhenTurningLeft()
        {
            double[] curvatures = Plan.Corners.Select(c => Plan.PointAt(c.MiddleDistance).Curvature).ToArray();

            Assert.That(curvatures[0], Is.EqualTo(1 / 25.0).Within(1e-9));
            Assert.That(curvatures[1], Is.LessThan(0));
            Assert.That(curvatures[2], Is.EqualTo(1 / 40.0).Within(1e-9));
        }
    }
}
