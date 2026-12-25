using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace RoadGenerator.Core.Tests
{
    public class JunctionRulesTests
    {
        [TestCase("city-avenue", 1)]
        [TestCase("city-two-lane", 2)]
        [TestCase("rural-two-lane", 2)]
        [TestCase("residential", 4)]
        [TestCase("rural-narrow", 4)]
        public void StandardTypes_HaveAClass(string id, int expected) =>
            Assert.That(JunctionRules.ClassOf(TestRoads.Type(id)), Is.EqualTo(expected));

        [Test]
        public void SlowTwoLane_IsThird()
        {
            RoadType type = TestRoads.Type("city-two-lane");
            type.DesignSpeed = 30;
            Assert.That(JunctionRules.ClassOf(type), Is.EqualTo(3));
        }

        [TestCase(1, 1, 12)]
        [TestCase(1, 2, 10)]
        [TestCase(1, 3, 5)]
        [TestCase(1, 4, 3)]
        [TestCase(2, 2, 10)]
        [TestCase(2, 3, 5)]
        [TestCase(2, 4, 3)]
        [TestCase(3, 3, 5)]
        [TestCase(3, 4, 3)]
        [TestCase(4, 4, 3)]
        public void CornerLength_FollowsTheTable(int first, int second, double expected)
        {
            Assert.That(JunctionRules.CornerLength(first, second), Is.EqualTo(expected));
            Assert.That(JunctionRules.CornerLength(second, first), Is.EqualTo(expected));
        }

        [TestCase(true, "city-avenue", "city-avenue", "city-two-lane", "city-two-lane")]
        [TestCase(true, "city-avenue", "city-avenue", "rural-two-lane")]
        [TestCase(false, "city-avenue", "city-avenue", "residential", "residential")]
        [TestCase(false, "rural-two-lane", "rural-two-lane", "rural-two-lane")]
        public void Median_IsCutWhereSignalsStand(bool expected, params string[] mouths)
        {
            IReadOnlyList<RoadType> types = mouths.Select(TestRoads.Type).ToArray();
            Assert.That(JunctionRules.CutsMedian(types), Is.EqualTo(expected));
        }
    }
}
