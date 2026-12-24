using System;
using NUnit.Framework;

namespace RoadGenerator.Core.Tests
{
    public class DesignStandardTests
    {
        [TestCase(60, 150, 0.05, 50, 1400, 1000)]
        [TestCase(50, 100, 0.06, 40, 800, 700)]
        [TestCase(40, 60, 0.07, 35, 450, 450)]
        [TestCase(30, 30, 0.08, 25, 250, 250)]
        [TestCase(20, 15, 0.09, 20, 100, 100)]
        public void For_ReturnsLegalLimits(
            int speed, double radius, double grade, double length, double crest, double sag)
        {
            DesignStandard standard = DesignStandard.For(speed);

            Assert.That(standard.Speed, Is.EqualTo(speed));
            Assert.That(standard.MinRadius, Is.EqualTo(radius));
            Assert.That(standard.MaxGrade, Is.EqualTo(grade));
            Assert.That(standard.MinVerticalLength, Is.EqualTo(length));
            Assert.That(standard.CrestRadius, Is.EqualTo(crest));
            Assert.That(standard.SagRadius, Is.EqualTo(sag));
        }

        [Test]
        public void For_RejectsUnsupportedSpeed()
        {
            Assert.That(DesignStandard.IsSupported(45), Is.False);
            Assert.Throws<ArgumentOutOfRangeException>(() => DesignStandard.For(45));
        }
    }
}
