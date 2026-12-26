using System.Linq;
using System.Text.Json;
using NUnit.Framework;

namespace RoadGenerator.Core.Tests
{
    public class JunctionEditDataTests : NetworkFixture
    {
        [Test]
        public void Clone_SharesNothing()
        {
            Network.JunctionEdits.Add(Edit(5, new MouthEdit { RoadId = 1, Crosswalk = EquipmentChoice.Off }));
            Network.Crosswalks.Add(new RoadCrosswalk { Id = 9, RoadId = 1, Distance = 30 });
            RoadNetwork copy = Network.Clone();
            copy.JunctionEdits[0].PlaceIds[0] = 6;
            copy.JunctionEdits[0].Control = JunctionControl.None;
            copy.JunctionEdits[0].Mouths[0].Crosswalk = EquipmentChoice.On;
            copy.FindCrosswalk(9).Distance = 40;

            Assert.That(Network.JunctionEdits[0].PlaceIds, Is.EqualTo(new[] { 5 }));
            Assert.That(Network.JunctionEdits[0].Control, Is.EqualTo(JunctionControl.Auto));
            Assert.That(Network.JunctionEdits[0].Mouths[0].Crosswalk, Is.EqualTo(EquipmentChoice.Off));
            Assert.That(Network.FindCrosswalk(9).Distance, Is.EqualTo(30));
        }

        [Test]
        public void IsEmpty_NeedsEverythingAutomatic()
        {
            Assert.That(Edit(5).IsEmpty);
            Assert.That(Edit(5, new MouthEdit { RoadId = 1 }).IsEmpty);
            Assert.That(Edit(5, new MouthEdit { StopLine = EquipmentChoice.On }).IsEmpty, Is.False);
            Assert.That(new JunctionEdit { Control = JunctionControl.Stop }.IsEmpty, Is.False);
        }

        [Test]
        public void NextId_SkipsCrosswalks()
        {
            Network.Crosswalks.Add(new RoadCrosswalk { Id = 9 });
            Use(Network);

            Assert.That(Network.NextId, Is.GreaterThanOrEqualTo(10));
        }

        [Test]
        public void Version_RisesOnlyWhenUsed()
        {
            int road = Add(City, (0, 0, 0), (100, 0, 0));
            Assert.That(Network.Version, Is.EqualTo(1));
            Network.Crosswalks.Add(new RoadCrosswalk { Id = 90, RoadId = road, Distance = 50 });
            Editor.SetType(road, Rural);

            Assert.That(Network.Version, Is.EqualTo(5));
        }

        [Test]
        public void OldData_HasNoEdits()
        {
            RoadNetwork old = JsonSerializer.Deserialize<RoadNetwork>(
                "{\"Version\":4,\"NextId\":1,\"Nodes\":[],\"Roads\":[],\"Crossings\":[]}",
                new JsonSerializerOptions { IncludeFields = true });

            Assert.That(old.JunctionEdits, Is.Empty);
            Assert.That(old.Crosswalks, Is.Empty);
            Assert.That(RoadNetworkValidator.Validate(old, Types), Is.Empty);
        }

        [Test]
        public void Validate_ReportsBrokenCrosswalks_AndKeepsThem()
        {
            int road = Add(City, (0, 0, 0), (100, 0, 0));
            Assert.That(Check(road, 50), Is.Empty);
            Assert.That(Check(99, 50), Is.EqualTo(new[] { NetworkProblemKind.MissingCrosswalkRoad }));
            Assert.That(Check(road, -1), Is.EqualTo(new[] { NetworkProblemKind.CrosswalkOffRoad }));
            Assert.That(Check(road, 101), Is.EqualTo(new[] { NetworkProblemKind.CrosswalkOffRoad }));
            Assert.That(Check(road, double.NaN), Is.EqualTo(new[] { NetworkProblemKind.InvalidNumber }));
            Assert.That(Network.Crosswalks, Has.Count.EqualTo(1));

            Network.Crosswalks[0].Id = road;
            Assert.That(Kinds(), Does.Contain(NetworkProblemKind.DuplicateId));

            NetworkProblemKind[] Check(int roadId, double distance)
            {
                Network.Crosswalks.Clear();
                Network.Crosswalks.Add(new RoadCrosswalk { Id = 90, RoadId = roadId, Distance = distance });
                return Kinds();
            }
        }

        [Test]
        public void Validate_ReportsAMissingPlace_AndKeepsTheEdit()
        {
            int road = Add(City, (0, 0, 0), (100, 0, 0));
            Network.JunctionEdits.Add(Edit(Road(road).StartNodeId));
            Assert.That(Kinds(), Is.Empty);
            Network.JunctionEdits[0].PlaceIds[0] = 77;

            Assert.That(Kinds(), Is.EqualTo(new[] { NetworkProblemKind.MissingJunctionPlace }));
            Assert.That(Network.JunctionEdits, Has.Count.EqualTo(1));
        }

        private NetworkProblemKind[] Kinds() =>
            RoadNetworkValidator.Validate(Network, Types).Select(problem => problem.Kind).ToArray();

        private static JunctionEdit Edit(int place, params MouthEdit[] mouths) =>
            new JunctionEdit { PlaceIds = { place }, Mouths = mouths.ToList() };
    }
}
