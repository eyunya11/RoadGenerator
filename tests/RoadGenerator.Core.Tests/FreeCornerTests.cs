using System;
using System.Linq;
using NUnit.Framework;

namespace RoadGenerator.Core.Tests
{
    public class FreeCornerTests
    {
        [Test]
        public void Begin_StartsFromTheCurrentArc()
        {
            RoadCorner corner = BeginFromArc(30);
            PlanCurve plan = Solve(corner, 50);

            Assert.That(corner.Mode, Is.EqualTo(CornerMode.Free));
            Assert.That(corner.StartLength, Is.EqualTo(30).Within(1e-6));
            Assert.That(corner.EndLength, Is.EqualTo(30).Within(1e-6));
            Assert.That(corner.StartHandle, Is.EqualTo(13.431458).Within(1e-6));
            Assert.That(corner.EndHandle, Is.EqualTo(13.431458).Within(1e-6));

            var center = new Vec2(20, 30);
            for (double s = plan.Corners[0].StartDistance; s <= plan.Corners[0].EndDistance; s += 0.1)
            {
                Assert.That((plan.PointAt(s).Position - center).Length, Is.EqualTo(30).Within(0.01), $"{s} m");
            }

            Assert.That(plan.Corners[0].Radius, Is.EqualTo(30).Within(0.9));
            Assert.That(plan.Corners[0].Issue, Is.EqualTo(CornerIssue.None));
        }

        [TestCase(0.0, false)]
        [TestCase(30.0, true)]
        [TestCase(179.0, false)]
        public void Begin_NeedsACurve(double degrees, bool expected)
        {
            double turn = degrees * Math.PI / 180;
            var corner = new RoadCorner { Position = new Vec3(50, 0, 0), Mode = CornerMode.Fixed, Radius = 25 };
            var end = new Vec2(50 + 50 * Math.Cos(turn), 50 * Math.Sin(turn));
            SolvedCorner solved = PlanSolver.Solve(new Vec2(0, 0), new[] { corner }, end, 4, 4).Corners[0];

            Assert.That(FreeCorner.Begin(corner, solved), Is.EqualTo(expected));
            Assert.That(corner.Mode, Is.EqualTo(expected ? CornerMode.Free : CornerMode.Fixed));
        }

        [Test]
        public void Curve_JoinsTheLinesSmoothly()
        {
            PlanCurve plan = Solve(Free(40, 5, 12, 20), 50);

            PlanAssert.IsConnected(plan);
            foreach (PlanSegment segment in plan.Segments.Skip(1))
            {
                Vec2 before = plan.PointAt(segment.StartDistance - 1e-11).Direction;
                Assert.That((plan.PointAt(segment.StartDistance).Direction - before).Length, Is.LessThan(1e-9));
            }
        }

        [TestCase(40, 40, 20, 20, 90)]
        [TestCase(5, 5, 20, 20, 170)]
        [TestCase(30, 30, 0, 30, 120)]
        [TestCase(2, 14, 35, 28, 180)]
        public void HandlesAtTheFarEnd_StillJoinSmoothly(
            double startLength, double startHandle, double endHandle, double endLength, double degrees)
        {
            double turn = degrees * Math.PI / 180;
            RoadCorner corner = Free(startLength, startHandle, endHandle, endLength);
            corner.Position = new Vec3(100, 0, 0);
            var end = new Vec3(100 + 100 * Math.Cos(turn), 0, 100 * Math.Sin(turn));
            foreach (RoadType type in StandardRoadTypes.All)
            {
                RoadShape shape = TestRoads.Shape(type, new Vec3(0, 0, 0), new[] { corner }, end);
                foreach (PlanSegment segment in shape.Plan.Segments.Skip(1))
                {
                    Vec2 before = shape.Plan.PointAt(segment.StartDistance - 1e-3).Direction;
                    Vec2 after = shape.Plan.PointAt(segment.StartDistance + 1e-3).Direction;
                    Assert.That(Vec2.Dot(before, after), Is.GreaterThan(0.99), type.Id);
                }

                foreach (MeshQuality quality in new[] { MeshQuality.Realistic, MeshQuality.Simple, MeshQuality.Collision })
                {
                    for (int level = 0; level < 3; level++)
                    {
                        MeshAssert.IsValid(RoadMeshBuilder.Build(
                            shape, type, Array.Empty<RoadRange>(), quality.AtLevel(level)));
                    }
                }
            }
        }

        [Test]
        public void BothSides_CanHaveDifferentLengths()
        {
            PlanCurve plan = Solve(Free(40, 20, 10, 20), 50);
            SolvedCorner solved = plan.Corners[0];

            Assert.That((plan.PointAt(solved.StartDistance).Position - new Vec2(10, 0)).Length, Is.LessThan(1e-9));
            Assert.That((plan.PointAt(solved.EndDistance).Position - new Vec2(50, 20)).Length, Is.LessThan(1e-9));
        }

        [Test]
        public void ShortLeg_ShrinksThatSideOnly()
        {
            SolvedCorner solved = Solve(BeginFromArc(30), 20).Corners[0];

            Assert.That(solved.StartLength, Is.EqualTo(20).Within(1e-6));
            Assert.That(solved.StartHandle, Is.EqualTo(8.954305).Within(1e-6));
            Assert.That(solved.EndLength, Is.EqualTo(30).Within(1e-6));
            Assert.That(solved.Issue, Is.EqualTo(CornerIssue.Shortened));
        }

        [Test]
        public void TooSharp_IsPinched_AndNotWidened()
        {
            SolvedCorner solved = Solve(Free(3, 1, 1, 3), 50).Corners[0];

            Assert.That(solved.StartLength, Is.EqualTo(3).Within(1e-6));
            Assert.That(solved.Radius, Is.LessThan(4.5));
            Assert.That(solved.Issue, Is.EqualTo(CornerIssue.Pinched));
        }

        [TestCase(CornerMode.Largest)]
        [TestCase(CornerMode.Fixed)]
        public void End_RestoresTheFormerMode(CornerMode mode)
        {
            var corner = new RoadCorner { Position = new Vec3(50, 0, 0), Mode = mode, Radius = 25 };
            FreeCorner.Begin(corner, Solve(corner, 50).Corners[0]);
            FreeCorner.Begin(corner, Solve(corner, 50).Corners[0]);

            FreeCorner.End(corner);

            Assert.That(corner.Mode, Is.EqualTo(mode));
            Assert.That(corner.Radius, Is.EqualTo(25));
        }

        [Test]
        public void Distance_IsMeasuredAlongTheCurve()
        {
            PlanCurve plan = Solve(Free(45, 5, 20, 25), 50);
            SolvedCorner corner = plan.Corners[0];
            for (double s = corner.StartDistance; s + 0.1 <= corner.EndDistance; s += 0.1)
            {
                double gap = (plan.PointAt(s + 0.1).Position - plan.PointAt(s).Position).Length;
                Assert.That(gap, Is.EqualTo(0.1).Within(0.0005), $"{s} m");
                Assert.That(plan.Nearest(plan.PointAt(s).Position).Distance, Is.EqualTo(s).Within(1e-6));
            }
        }

        [TestCase(30, 30, 30, 30)]
        [TestCase(30, 0, 0, 30)]
        [TestCase(30, 99, -5, 30)]
        [TestCase(0, 0, 0, 0)]
        public void ExtremeHandles_StayFinite(double startLength, double startHandle, double endHandle, double endLength)
        {
            PlanCurve plan = Solve(Free(startLength, startHandle, endHandle, endLength), 50);

            PlanAssert.IsConnected(plan);
            Assert.That(double.IsNaN(plan.Corners[0].Radius), Is.False);
            for (double s = 0; s <= plan.Length; s += 0.1)
            {
                double curvature = plan.PointAt(s).Curvature;
                Assert.That(double.IsNaN(curvature) || double.IsInfinity(curvature), Is.False, $"{s} m");
            }
        }

        private static RoadCorner BeginFromArc(double radius)
        {
            var corner = new RoadCorner { Position = new Vec3(50, 0, 0), Mode = CornerMode.Fixed, Radius = radius };
            FreeCorner.Begin(corner, Solve(corner, 50).Corners[0]);
            return corner;
        }

        private static RoadCorner Free(double startLength, double startHandle, double endHandle, double endLength) =>
            new RoadCorner
            {
                Position = new Vec3(50, 0, 0),
                Mode = CornerMode.Free,
                StartLength = startLength,
                StartHandle = startHandle,
                EndHandle = endHandle,
                EndLength = endLength,
            };

        /// <summary>直角の道路。角は (50,0)。前の直線の長さを変えられる。</summary>
        private static PlanCurve Solve(RoadCorner corner, double firstLeg) =>
            PlanSolver.Solve(new Vec2(50 - firstLeg, 0), new[] { corner }, new Vec2(50, 50), 4, 4);
    }
}
