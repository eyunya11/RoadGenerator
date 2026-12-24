using System;
using NUnit.Framework;

namespace RoadGenerator.Core.Tests
{
    public class Vec2Tests
    {
        [Test]
        public void Left_OfForward_IsMinusX()
        {
            Vec2 left = new Vec2(0, 1).Left();

            Assert.That(left.X, Is.EqualTo(-1).Within(1e-12));
            Assert.That(left.Z, Is.EqualTo(0).Within(1e-12));
        }

        [Test]
        public void Cross_IsPositive_WhenTurningLeft()
        {
            Assert.That(Vec2.Cross(new Vec2(1, 0), new Vec2(0, 1)), Is.EqualTo(1));
        }

        [Test]
        public void Rotate_ByQuarterTurn_MatchesLeft()
        {
            Vec2 rotated = new Vec2(3, 4).Rotate(Math.PI / 2);

            Assert.That(rotated.X, Is.EqualTo(-4).Within(1e-12));
            Assert.That(rotated.Z, Is.EqualTo(3).Within(1e-12));
        }
    }
}
