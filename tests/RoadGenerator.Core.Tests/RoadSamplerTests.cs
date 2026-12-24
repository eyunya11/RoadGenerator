using System;
using System.Linq;
using NUnit.Framework;

namespace RoadGenerator.Core.Tests
{
    public class RoadSamplerTests
    {
        private static readonly RoadType Type = TestRoads.Type("residential");

        [Test]
        public void Straight_UsesOnlyTheRequiredDistances()
        {
            double[] distances = RoadSampler.Sample(
                TestRoads.Straight(Type), 0.02, 2, 2, new[] { 70.0, 30, 30, -5, 105 });

            Assert.That(distances, Is.EqualTo(new[] { 0.0, 30, 70, 100 }).Within(1e-9));
        }

        [Test]
        public void Arc_StaysWithinTheError()
        {
            RoadShape shape = Arc();
            double[] distances = RoadSampler.Sample(shape, 0.02, 2, 2, Array.Empty<double>());
            for (int i = 1; i < distances.Length; i++)
            {
                // 外側の端と、弦の真ん中との離れ。左へ曲がるので、外側は右。
                Vec2 a = shape.Plan.PointAt(distances[i - 1]).Offset(-2);
                Vec2 b = shape.Plan.PointAt(distances[i]).Offset(-2);
                Vec2 middle = shape.Plan.PointAt((distances[i - 1] + distances[i]) / 2).Offset(-2);
                Assert.That((middle - (a + b) * 0.5).Length, Is.LessThanOrEqualTo(0.02));
            }

            Assert.That(
                RoadSampler.Sample(shape, 0.5, 2, 2, Array.Empty<double>()).Length, Is.LessThan(distances.Length));
        }

        [Test]
        public void Slope_AddsPointsOnlyOnTheCurve()
        {
            RoadShape shape = TestRoads.Shape(
                TestRoads.Type("city-avenue"), new Vec3(0, 0, 0), new Vec3(200, 10, 0), new Vec3(400, 0, 0));
            double[] distances = RoadSampler.Sample(shape, 0.02, 2, 2, Array.Empty<double>());

            Assert.That(distances.Count(s => s > 0 && s < 130 - 1e-6), Is.Zero);
            Assert.That(distances.Count(s => s > 130 + 1e-6 && s < 270 - 1e-6), Is.GreaterThan(3));
        }

        [TestCase(0)]
        [TestCase(-1)]
        [TestCase(double.NaN)]
        public void BadError_DoesNotHang(double error)
        {
            Assert.That(RoadSampler.Sample(Arc(), error, 2, 2, Array.Empty<double>()).Length, Is.LessThan(5000));
        }

        private static RoadShape Arc() =>
            TestRoads.Shape(Type, new Vec3(0, 0, 0), new Vec3(50, 0, 0), new Vec3(50, 0, 50));
    }
}
