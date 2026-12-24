using System.Linq;
using NUnit.Framework;

namespace RoadGenerator.Core.Tests
{
    public class RoadProfileTests : TidyingFixture
    {
        [TestCase(8)]
        [TestCase(-8)]
        public void SteepestGrade_IsTheSameAsTheWarnings(double height)
        {
            // いちばん急な所が1点だけになり、一定の間隔で測ると見落とす。
            int road = Add(City, (0, 0, 0), (61, height / 2, 0), (120, height, 0));
            SetHeights(road, (45, 0), (70.3, height));
            double expected = Shape(road).Heights.SteepestGrade;
            RoadProfile profile = RoadProfile.Along(Network, Types, Whole(road).Parts);
            Assert.That(profile.SteepestGrade, Is.EqualTo(expected).Within(1e-9));
        }

        [Test]
        public void Profile_FollowsTheHill()
        {
            int road = Add(City, (0, 0, 0), (200, 0, 0));
            SetHeights(road, (100, 4));
            RoadProfile profile = RoadProfile.Along(Network, Types, Whole(road).Parts);

            Assert.That(profile.Length, Is.EqualTo(200).Within(1e-9));
            Assert.That(profile.SteepestGrade, Is.EqualTo(0.04).Within(1e-9));
            Assert.That(profile.Distances, Has.Count.EqualTo(200));
            Assert.That(profile.Distances.First(), Is.Zero);
            Assert.That(profile.Distances.Last(), Is.EqualTo(200).Within(1e-9));
            Assert.That(profile.Heights.Max(), Is.EqualTo(3.64).Within(0.01));
        }

        [Test]
        public void ReversedRoad_IsReadBackwards()
        {
            int first = Add(City, (0, 0, 0), (100, 0, 0));
            int second = Add(Rural, (200, 7, 0), (100, 0, 0));
            RoadProfile profile = RoadProfile.Along(Network, Types, Whole(first, second).Parts);

            Assert.That(profile.SteepestGrade, Is.EqualTo(0.07).Within(1e-9));
            Assert.That(profile.Heights, Is.Ordered);
            Assert.That(profile.Heights.Last(), Is.EqualTo(7).Within(1e-9));
        }

        [Test]
        public void MissingRoad_HasNoProfile()
        {
            int road = Add(City, (0, 0, 0), (200, 0, 0));
            RoadPath path = Whole(road);
            Editor.RemoveRoad(road);
            Assert.That(RoadProfile.Along(Network, Types, path.Parts), Is.Null);
        }
    }
}
