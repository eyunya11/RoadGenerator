using System;
using System.Linq;
using NUnit.Framework;

namespace RoadGenerator.Core.Tests
{
    public class ProfileSolverTests
    {
        private const double Tolerance = 1e-9;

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
                plan, ProfileSolver.Solve(plan, 0, new[] { corner }, 16, DesignStandard.For(40)));
            RoadPoint middle = shape.PointAt(plan.Corners[0].MiddleDistance);

            Assert.That(shape.Length, Is.EqualTo(plan.Length));
            Assert.That(middle.Position.Y, Is.EqualTo(8).Within(1e-9));
            Assert.That(middle.Grade, Is.EqualTo(grade).Within(1e-9));
            Assert.That(middle.Curvature, Is.EqualTo(1 / 30.0).Within(1e-9));
            Assert.That(shape.PointAt(shape.Length).Position.Y, Is.EqualTo(16).Within(1e-9));
        }

        /// <summary>一直線の道路。始点から測った距離と高さを渡す。</summary>
        private static HeightProfile Solve(int speed, params (double X, double Y)[] points)
        {
            RoadCorner[] corners = points.Skip(1).Take(points.Length - 2)
                .Select(p => new RoadCorner { Position = new Vec3(p.X, p.Y, 0) }).ToArray();
            (double X, double Y) end = points[points.Length - 1];
            PlanCurve plan = PlanSolver.Solve(new Vec2(0, 0), corners, new Vec2(end.X, 0), 2, 2);
            return ProfileSolver.Solve(plan, points[0].Y, corners, end.Y, DesignStandard.For(speed));
        }
    }
}
