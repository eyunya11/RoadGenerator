using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace RoadGenerator.Core.Tests
{
    public class PlanSolverTests
    {
        private const double Tolerance = 1e-6;

        [Test]
        public void StraightRoad_HasNoCorners()
        {
            PlanCurve plan = Solve(2, (0, 0), (100, 0));

            Assert.That(plan.Length, Is.EqualTo(100).Within(Tolerance));
            Assert.That(plan.PointAt(40).Position.X, Is.EqualTo(40).Within(Tolerance));
            Assert.That(plan.Corners, Is.Empty);
        }

        [Test]
        public void Largest_UsesTheWholeLegs()
        {
            PlanCurve plan = Solve(2, (0, 0), (50, 0), (50, 50));

            Assert.That(plan.Corners[0].Radius, Is.EqualTo(50).Within(Tolerance));
            Assert.That(plan.Corners[0].Turn, Is.EqualTo(Math.PI / 2).Within(Tolerance));
            Assert.That(plan.Length, Is.EqualTo(78.539816).Within(Tolerance));
        }

        [Test]
        public void Fixed_KeepsTheRequestedRadius()
        {
            PlanCurve plan = PlanSolver.Solve(
                new Vec2(0, 0), new[] { Corner(50, 0, 15) }, new Vec2(50, 50), 2, 2);

            SolvedCorner corner = plan.Corners[0];
            Assert.That(corner.Radius, Is.EqualTo(15).Within(Tolerance));
            Assert.That(corner.StartDistance, Is.EqualTo(35).Within(Tolerance));
            Assert.That(corner.MiddleDistance, Is.EqualTo(46.780972).Within(Tolerance));
            Assert.That(corner.EndDistance, Is.EqualTo(58.561945).Within(Tolerance));
            Assert.That(corner.LargestRadius, Is.EqualTo(50).Within(Tolerance));
            Assert.That(corner.Issue, Is.EqualTo(CornerIssue.None));
            Assert.That(plan.Length, Is.EqualTo(93.561945).Within(Tolerance));
        }

        [Test]
        public void TwoLargestCorners_ShareTheLegEvenly()
        {
            PlanCurve plan = Solve(2, (0, 0), (40, 0), (40, 60), (100, 60));

            Assert.That(plan.Corners.Select(c => c.Radius), Is.EqualTo(new[] { 30.0, 30.0 }).Within(Tolerance));
        }

        [Test]
        public void FixedCorner_TakesItsShareFirst()
        {
            PlanCurve plan = PlanSolver.Solve(
                new Vec2(0, 0), new[] { Corner(40, 0, 10), Corner(40, 60) }, new Vec2(100, 60), 2, 2);

            Assert.That(plan.Corners.Select(c => c.Radius), Is.EqualTo(new[] { 10.0, 50.0 }).Within(Tolerance));
        }

        [Test]
        public void UnusedRoom_GoesToTheNeighbour()
        {
            PlanCurve plan = Solve(2, (0, 0), (20, 0), (20, 60), (80, 60));

            Assert.That(plan.Corners.Select(c => c.Radius), Is.EqualTo(new[] { 20.0, 40.0 }).Within(Tolerance));
        }

        [TestCase(50, 1, 5.5, 6, CornerIssue.Widened)]
        [TestCase(50, 80, 2, 50, CornerIssue.Shortened)]
        [TestCase(3, 1, 5.5, 3, CornerIssue.Pinched)]
        public void Fixed_ReportsWhatItHadToChange(
            double leg, double requested, double width, double expected, CornerIssue issue)
        {
            PlanCurve plan = PlanSolver.Solve(
                new Vec2(0, 0), new[] { Corner(leg, 0, requested) }, new Vec2(leg, leg), width, width);

            Assert.That(plan.Corners[0].Radius, Is.EqualTo(expected).Within(Tolerance));
            Assert.That(plan.Corners[0].Issue, Is.EqualTo(issue));
        }

        [Test]
        public void Largest_IsPinched_WhenLegsAreTooShort()
        {
            PlanCurve plan = Solve(5.5, (0, 0), (3, 0), (3, 3));

            Assert.That(plan.Corners[0].Radius, Is.EqualTo(3).Within(Tolerance));
            Assert.That(plan.Corners[0].Issue, Is.EqualTo(CornerIssue.Pinched));
        }

        [TestCase(50, 2.5)]
        [TestCase(-50, 8.5)]
        public void SmallestRadius_DependsOnTheInnerSide(double endZ, double expected)
        {
            PlanCurve plan = PlanSolver.Solve(
                new Vec2(0, 0), new[] { Corner(50, 0, 1) }, new Vec2(50, endZ), 2, 8);

            Assert.That(plan.Corners[0].Radius, Is.EqualTo(expected).Within(Tolerance));
        }

        [Test]
        public void CornerOnAStraightLine_AddsNoCurve()
        {
            PlanCurve plan = Solve(2, (0, 0), (50, 0), (100, 0));

            Assert.That(plan.Length, Is.EqualTo(100).Within(Tolerance));
            Assert.That(plan.Corners[0].Radius, Is.EqualTo(double.PositiveInfinity));
            Assert.That(plan.Corners[0].StartDistance, Is.EqualTo(50).Within(Tolerance));
            Assert.That(plan.Corners[0].EndDistance, Is.EqualTo(50).Within(Tolerance));
        }

        [Test]
        public void CornerAtTheEndPoint_IsKept_WhenTheRoadComesBack()
        {
            PlanCurve plan = Solve(2, (0, 0), (50, 0), (80, 40), (20, 40), (50, 0));

            Assert.That(plan.Corners.Select(c => c.Index), Is.EqualTo(new[] { 0, 1, 2 }));
            Assert.That(plan.Nearest(new Vec2(20, 0)).Gap, Is.LessThan(1e-9));
        }

        [Test]
        public void FoldedCorner_BendsAtMostFourDegrees()
        {
            foreach (double end in new[] { 0.0, 20, 60 })
            {
                PlanCurve plan = Solve(2, (0, 0), (100, 0), (end, 0), (end, 40));
                foreach (PlanSegment segment in plan.Segments.Skip(1))
                {
                    Vec2 before = plan.PointAt(segment.StartDistance - 1e-9).Direction;
                    Vec2 after = plan.PointAt(segment.StartDistance + 1e-9).Direction;
                    Assert.That(Vec2.Dot(before, after), Is.GreaterThan(Math.Cos(4.1 * Math.PI / 180)));
                }
            }
        }

        [Test]
        public void ThreeCloseFixedCorners_StillFit()
        {
            PlanCurve plan = PlanSolver.Solve(
                new Vec2(0, 0),
                new[] { Corner(10, 0, 30), Corner(10, 10, 30), Corner(20, 10, 30) },
                new Vec2(20, 20), 1, 1);

            PlanAssert.IsConnected(plan);
        }

        private static IEnumerable<TestCaseData> AwkwardRoads()
        {
            yield return new TestCaseData(new[] { (0.0, 0.0), (50.0, 0.0), (0.0, 0.0) }).SetName("折り返し");
            yield return new TestCaseData(new[] { (0.0, 0.0), (50.0, 0.0), (0.0, 0.5) }).SetName("ほぼ折り返し");
            yield return new TestCaseData(new[] { (0.0, 0.0), (50.0, 0.0), (50.0, 0.0), (50.0, 50.0) }).SetName("重なった角");
            yield return new TestCaseData(new[] { (0.0, 0.0), (0.0, 0.0), (50.0, 0.0), (50.0, 0.0) }).SetName("端に重なった角");
            yield return new TestCaseData(new[] { (0.0, 0.0), (0.0, 0.0) }).SetName("長さのない道路");
        }

        [TestCaseSource(nameof(AwkwardRoads))]
        public void AwkwardRoads_StayFiniteAndConnected((double X, double Z)[] points)
        {
            PlanCurve plan = Solve(2, points);

            Assert.That(double.IsNaN(plan.Length) || double.IsInfinity(plan.Length), Is.False);
            PlanAssert.IsConnected(plan);
        }

        private static PlanCurve Solve(double width, params (double X, double Z)[] points)
        {
            RoadCorner[] corners = points.Skip(1).Take(points.Length - 2).Select(p => Corner(p.X, p.Z)).ToArray();
            (double X, double Z) start = points[0];
            (double X, double Z) end = points[points.Length - 1];
            return PlanSolver.Solve(new Vec2(start.X, start.Z), corners, new Vec2(end.X, end.Z), width, width);
        }

        private static RoadCorner Corner(double x, double z, double radius = 0) => new RoadCorner
        {
            Position = new Vec3(x, 0, z),
            Mode = radius > 0 ? CornerMode.Fixed : CornerMode.Largest,
            Radius = radius,
        };
    }
}
