using System.Linq;
using System.Text.Json;
using NUnit.Framework;

namespace RoadGenerator.Core.Tests
{
    public class RoadCrossingDataTests : NetworkFixture
    {
        [Test]
        public void Clone_DoesNotShareCrossings()
        {
            RoadCrossing crossing = AddCrossing(7, 1, 2);
            RoadNetwork copy = Network.Clone();
            copy.FindCrossing(7).FirstDistance = 99;

            Assert.That(crossing.FirstDistance, Is.EqualTo(50));
        }

        [Test]
        public void NextId_SkipsCrossings()
        {
            AddCrossing(7, 0, 0);
            Use(Network);

            Assert.That(Network.NextId, Is.GreaterThanOrEqualTo(8));
        }

        [Test]
        public void RemovedRoad_TakesItsCrossings()
        {
            int first = Add(City, (0, 0, 0), (100, 0, 0));
            int second = Add(City, (0, 0, 50), (100, 0, 50));
            int third = Add(City, (0, 0, 100), (100, 0, 100));
            AddCrossing(70, first, second);
            AddCrossing(71, second, third);
            Editor.RemoveRoad(first);

            Assert.That(Network.Crossings.Select(crossing => crossing.Id), Is.EqualTo(new[] { 71 }));
        }

        [Test]
        public void Version_RisesOnlyWithCrossings()
        {
            int road = Add(City, (0, 0, 0), (100, 0, 0));
            int other = Add(City, (0, 0, 100), (100, 0, 100));
            Assert.That(Network.Version, Is.EqualTo(1));

            // 相手のない交わりは、編集しても消えない。
            AddCrossing(70, other, 99);
            Editor.SetType(road, Rural);
            Assert.That(Network.Version, Is.EqualTo(4));
        }

        [Test]
        public void IsJunction_NeedsTheKindAndNoMark()
        {
            Assert.That(new RoadCrossing().IsJunction);
            Assert.That(new RoadCrossing { IsIgnored = true }.IsJunction, Is.False);
            Assert.That(new RoadCrossing { Kind = CrossingKind.Separate }.IsJunction, Is.False);
            Assert.That(new RoadCrossing { Kind = CrossingKind.TooSharp }.IsJunction, Is.False);
        }

        [Test]
        public void OldData_HasNoCrossings()
        {
            RoadNetwork old = JsonSerializer.Deserialize<RoadNetwork>(
                "{\"Version\":3,\"NextId\":1,\"Nodes\":[],\"Roads\":[]}",
                new JsonSerializerOptions { IncludeFields = true });

            Assert.That(old.Crossings, Is.Empty);
            Assert.That(RoadNetworkValidator.Validate(old, Types), Is.Empty);
        }

        private RoadCrossing AddCrossing(int id, int first, int second)
        {
            var crossing = new RoadCrossing
            {
                Id = id, FirstRoadId = first, FirstDistance = 50, SecondRoadId = second, SecondDistance = 50,
            };
            Network.Crossings.Add(crossing);
            return crossing;
        }
    }
}
