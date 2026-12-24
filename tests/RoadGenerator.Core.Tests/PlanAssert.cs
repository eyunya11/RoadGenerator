using NUnit.Framework;

namespace RoadGenerator.Core.Tests
{
    public static class PlanAssert
    {
        /// <summary>0.1 mごとに進めて、数値が有限で、位置が飛ばないことを確かめる。</summary>
        public static void IsConnected(PlanCurve plan)
        {
            const double step = 0.1;
            Vec2 previous = plan.PointAt(0).Position;
            for (double s = 0; s <= plan.Length + step; s += step)
            {
                PlanPoint point = plan.PointAt(s);
                Assert.That(new Vec3(point.Position, point.Direction.X + point.Direction.Z).IsFinite, $"{s} m");
                Assert.That(point.Direction.Length, Is.EqualTo(1).Within(1e-9), $"{s} m");
                Assert.That((point.Position - previous).Length, Is.LessThan(step + 1e-6), $"{s} m");
                previous = point.Position;
            }
        }
    }
}
