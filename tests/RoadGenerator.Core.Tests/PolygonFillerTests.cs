using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace RoadGenerator.Core.Tests
{
    public class PolygonFillerTests
    {
        private static readonly Vec3[] Nothing = Array.Empty<Vec3>();

        [Test]
        public void Square() => AssertFills(16, Nothing, (0, 0), (0, 4), (4, 4), (4, 0));

        [Test]
        public void CounterClockwise_FacesUpToo() => AssertFills(16, Nothing, (4, 0), (4, 4), (0, 4), (0, 0));

        [Test]
        public void LShape() => AssertFills(12, Nothing, (0, 0), (0, 4), (2, 4), (2, 2), (4, 2), (4, 0));

        [Test]
        public void PointsOnALine_AreAllUsed()
        {
            List<int> triangles = AssertFills(
                16, Nothing, (0, 0), (0, 1), (0, 2), (0, 3), (0, 4), (2, 4), (4, 4), (4, 0), (3, 0), (1, 0));
            Assert.That(triangles.Distinct().Count(), Is.EqualTo(10));
            Assert.That(triangles, Has.Count.EqualTo(8 * 3));
        }

        [Test]
        public void InnerPoint_BecomesAVertex()
        {
            List<int> triangles = AssertFills(16, new[] { new Vec3(1, 5, 2) }, (0, 0), (0, 4), (4, 4), (4, 0));
            Assert.That(triangles, Has.Count.EqualTo(4 * 3));
            Assert.That(triangles.Count(index => index == 4), Is.EqualTo(4));
        }

        [Test]
        public void InnerPointOutside_IsNotUsed() =>
            AssertFills(16, new[] { new Vec3(9, 0, 9) }, (0, 0), (0, 4), (4, 4), (4, 0));

        [Test]
        public void FigureEight_IsRefused()
        {
            Vec3[] outline = { new Vec3(0, 0, 0), new Vec3(4, 0, 4), new Vec3(4, 0, 0), new Vec3(0, 0, 4) };
            Assert.That(PolygonFiller.TryFill(outline, Nothing, out _), Is.False);
        }

        [Test]
        public void TooFewPoints_AreRefused() =>
            Assert.That(PolygonFiller.TryFill(new[] { new Vec3(0, 0, 0), new Vec3(4, 0, 4) }, Nothing, out _), Is.False);

        private static List<int> AssertFills(double area, Vec3[] inner, params (double X, double Z)[] outline)
        {
            Vec3[] points = outline.Select(p => new Vec3(p.X, 0, p.Z)).ToArray();
            Assert.That(PolygonFiller.TryFill(points, inner, out List<int> triangles));
            Vec3[] all = points.Concat(inner).ToArray();
            double total = 0;
            for (int i = 0; i < triangles.Count; i += 3)
            {
                Vec3 a = all[triangles[i]];
                double up = Vec3.Cross(all[triangles[i + 1]] - a, all[triangles[i + 2]] - a).Y;
                Assert.That(up, Is.Positive);
                total += up / 2;
            }

            Assert.That(total, Is.EqualTo(area).Within(1e-9));
            return triangles;
        }
    }
}
