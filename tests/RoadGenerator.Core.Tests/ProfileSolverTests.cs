using System;
using System.Linq;
using NUnit.Framework;

namespace RoadGenerator.Core.Tests
{
    public class ProfileSolverTests
    {
        private const double Tolerance = 1e-9;
        private static readonly RoadHeight[] NoHeights = Array.Empty<RoadHeight>();

        [Test]
        public void ConstantSlope_HasNoCurve()
        {
            HeightProfile heights = Solve(40, (0, 0), (100, 10));

            Assert.That(heights.GradeAt(0), Is.EqualTo(0.1).Within(Tolerance));
            Assert.That(heights.GradeAt(100), Is.EqualTo(0.1).Within(Tolerance));
            Assert.That(heights.HeightAt(50), Is.EqualTo(5).Within(Tolerance));
            Assert.That(heights.HeightAt(-5), Is.EqualTo(0).Within(Tolerance));
            Assert.That(heights.HeightAt(105), Is.EqualTo(10).Within(Tolerance));
            Assert.That(heights.KeyDistances, Is.Empty);
        }

        [Test]
        public void Sag_UsesTheMinimumLength()
        {
            HeightProfile heights = Solve(40, (0, 0), (100, 0), (200, 5));

            Assert.That(heights.KeyDistances, Is.EqualTo(new[] { 82.5, 117.5 }).Within(Tolerance));
            Assert.That(heights.HeightAt(82.5), Is.EqualTo(0).Within(Tolerance));
            Assert.That(heights.HeightAt(100), Is.EqualTo(0.21875).Within(Tolerance));
            Assert.That(heights.HeightAt(117.5), Is.EqualTo(0.875).Within(Tolerance));
            Assert.That(heights.SteepestGrade, Is.EqualTo(0.05).Within(Tolerance));
            Assert.That(heights.GradeAt(heights.SteepestDistance), Is.EqualTo(0.05).Within(Tolerance));
        }

        [Test]
        public void Crest_UsesTheRadius()
        {
            HeightProfile heights = Solve(60, (0, 0), (200, 10), (400, 0));

            Assert.That(heights.KeyDistances, Is.EqualTo(new[] { 130.0, 270.0 }).Within(Tolerance));
            Assert.That(heights.HeightAt(200), Is.EqualTo(8.25).Within(Tolerance));
        }

        [Test]
        public void ShortRoad_UsesTheWholeLength()
        {
            HeightProfile heights = Solve(60, (0, 0), (40, 4), (80, 0));

            Assert.That(heights.KeyDistances, Is.EqualTo(new[] { 0.0, 80.0 }).Within(Tolerance));
            Assert.That(heights.HeightAt(0), Is.EqualTo(0).Within(Tolerance));
            Assert.That(heights.HeightAt(80), Is.EqualTo(0).Within(Tolerance));
        }

        [Test]
        public void Grade_ChangesGradually()
        {
            HeightProfile heights = Solve(20, (0, 0), (100, 6), (200, 0), (300, 9));
            for (double s = 0; s + 0.5 <= 300; s += 0.5)
            {
                double change = Math.Abs(heights.GradeAt(s + 0.5) - heights.GradeAt(s));
                Assert.That(change, Is.LessThanOrEqualTo(0.5 / 100 + Tolerance), $"{s} m");
            }
        }

        [Test]
        public void CornerHeight_IsReachedAtTheMiddleOfTheCurve()
        {
            var corner = new RoadCorner { Position = new Vec3(100, 8, 0), Mode = CornerMode.Fixed, Radius = 30 };
            PlanCurve plan = PlanSolver.Solve(new Vec2(0, 0), new[] { corner }, new Vec2(100, 100), 2, 2);
            double grade = 8 / plan.Corners[0].MiddleDistance;

            var shape = new RoadShape(
                plan, ProfileSolver.Solve(plan, 0, new[] { corner }, NoHeights, 16, DesignStandard.For(40)));
            RoadPoint middle = shape.PointAt(plan.Corners[0].MiddleDistance);

            Assert.That(shape.Length, Is.EqualTo(plan.Length));
            Assert.That(middle.Position.Y, Is.EqualTo(8).Within(1e-9));
            Assert.That(middle.Grade, Is.EqualTo(grade).Within(1e-9));
            Assert.That(middle.Curvature, Is.EqualTo(1 / 30.0).Within(1e-9));
            Assert.That(shape.PointAt(shape.Length).Position.Y, Is.EqualTo(16).Within(1e-9));
        }

        [Test]
        public void HeightPoint_BendsTheSlopeWithoutACorner()
        {
            HeightProfile heights = SolveHeights(200, (100, 4));

            Assert.That(heights.HeightAt(0), Is.EqualTo(0).Within(Tolerance));
            Assert.That(heights.HeightAt(50), Is.EqualTo(2).Within(Tolerance));
            Assert.That(heights.HeightAt(100), Is.EqualTo(3.64).Within(Tolerance));
            Assert.That(heights.HeightAt(200), Is.EqualTo(0).Within(Tolerance));
            Assert.That(heights.SteepestGrade, Is.EqualTo(0.04).Within(Tolerance));
        }

        [Test]
        public void HeightPoints_CanBeInAnyOrder()
        {
            HeightProfile sorted = SolveHeights(200, (60, 2), (140, 4));
            HeightProfile mixed = SolveHeights(200, (140, 4), (60, 2));
            for (double s = 0; s <= 200; s += 5)
            {
                Assert.That(mixed.HeightAt(s), Is.EqualTo(sorted.HeightAt(s)), $"{s} m");
            }
        }

        [Test]
        public void PointOnTheSlope_DoesNotChangeTheCurves()
        {
            // 折れ点の 4 m 先に、勾配の変わらない点がある。
            HeightProfile without = SolveHeights(150, (17.5, 0), (132.5, 6));
            HeightProfile with = SolveHeights(150, (17.5, 0), (21.5, 6 * 4 / 115.0), (132.5, 6));

            Assert.That(with.KeyDistances, Is.EqualTo(new[] { 0.0, 35, 115, 150 }).Within(1e-6));
            for (double s = 0; s <= 150; s += 1)
            {
                Assert.That(with.HeightAt(s), Is.EqualTo(without.HeightAt(s)).Within(1e-6), $"{s} m");
            }
        }

        [TestCase(-5)]
        [TestCase(0.005)]
        [TestCase(199.995)]
        [TestCase(205)]
        public void HeightPointOutsideOrAtTheEnd_IsIgnored(double distance)
        {
            HeightProfile heights = SolveHeights(200, (distance, 4));
            Assert.That(heights.KeyDistances, Is.Empty);
            Assert.That(heights.HeightAt(100), Is.EqualTo(0).Within(Tolerance));
        }

        [Test]
        public void HeightPointAtACorner_IsIgnored()
        {
            var corner = new RoadCorner { Position = new Vec3(100, 0, 0) };
            PlanCurve plan = PlanSolver.Solve(new Vec2(0, 0), new[] { corner }, new Vec2(200, 0), 2, 2);
            var height = new RoadHeight { Distance = 100.005, Height = 4 };
            HeightProfile heights =
                ProfileSolver.Solve(plan, 0, new[] { corner }, new[] { height }, 0, DesignStandard.For(40));
            Assert.That(heights.HeightAt(100), Is.EqualTo(0).Within(Tolerance));
        }

        /// <summary>両端の高さが、0 と、最後の高さの点と同じ（1つなら 0）になる直線の道路。40 km/h。</summary>
        private static HeightProfile SolveHeights(double length, params (double Distance, double Height)[] points)
        {
            PlanCurve plan = PlanSolver.Solve(
                new Vec2(0, 0), Array.Empty<RoadCorner>(), new Vec2(length, 0), 2, 2);
            RoadHeight[] heights = points
                .Select(p => new RoadHeight { Distance = p.Distance, Height = p.Height }).ToArray();
            double end = points.Length == 1 ? 0 : points.Max(p => p.Height);
            return ProfileSolver.Solve(plan, 0, Array.Empty<RoadCorner>(), heights, end, DesignStandard.For(40));
        }

        /// <summary>一直線の道路。始点から測った距離と高さを渡す。</summary>
        private static HeightProfile Solve(int speed, params (double X, double Y)[] points)
        {
            RoadCorner[] corners = points.Skip(1).Take(points.Length - 2)
                .Select(p => new RoadCorner { Position = new Vec3(p.X, p.Y, 0) }).ToArray();
            (double X, double Y) end = points[points.Length - 1];
            PlanCurve plan = PlanSolver.Solve(new Vec2(0, 0), corners, new Vec2(end.X, 0), 2, 2);
            return ProfileSolver.Solve(plan, points[0].Y, corners, NoHeights, end.Y, DesignStandard.For(speed));
        }
    }
}
