using System.Linq;
using NUnit.Framework;

namespace RoadGenerator.Core.Tests
{
    public class RoadSelectionTests
    {
        private const string City = "city-two-lane";
        private const string Rural = "rural-two-lane";

        private RoadNetwork _network;
        private RoadNetworkEditor _editor;
        private RoadSelection _selection;

        [SetUp]
        public void SetUp()
        {
            _network = new RoadNetwork();
            _editor = new RoadNetworkEditor(_network, new RoadTypeLibrary(StandardRoadTypes.All));
            _selection = new RoadSelection();
        }

        [Test]
        public void TogglingTwice_LeavesNothing()
        {
            int road = Add(City, (0, 0), (50, 0), (50, 50));

            _selection.Toggle(_network, RoadPointId.Corner(road, 0));
            _selection.ToggleRoad(_network, road);
            Assert.That(_selection.Count, Is.EqualTo(2));
            Assert.That(_selection.AllPoints(_network), Has.Count.EqualTo(3).And.Unique);

            _selection.Toggle(_network, RoadPointId.Corner(road, 0));
            _selection.ToggleRoad(_network, road);
            Assert.That(_selection.IsEmpty);
        }

        [Test]
        public void ReversedRoad_LosesItsCorners()
        {
            int road = Add(City, (0, 0), (50, 0), (50, 50), (100, 50));
            _selection.Toggle(_network, RoadPointId.Corner(road, 0));
            _selection.ToggleRoad(_network, road);
            _editor.Reverse(road);

            // 並び順が逆になり、同じ番号が別の角を指す。
            _selection.Prune(_network);
            Assert.That(_selection.Points, Is.Empty);
            Assert.That(_selection.RoadIds, Is.EqualTo(new[] { road }));
        }

        [Test]
        public void Select_LeavesOnlyOne()
        {
            int road = Add(City, (0, 0), (50, 0), (50, 50));
            _selection.ToggleRoad(_network, road);

            _selection.Select(_network, RoadPointId.Corner(road, 0));
            Assert.That(_selection.RoadIds, Is.Empty);
            Assert.That(_selection.Points, Is.EqualTo(new[] { RoadPointId.Corner(road, 0) }));

            _selection.SelectRoad(_network, road);
            Assert.That(_selection.Points, Is.Empty);
            Assert.That(_selection.RoadIds, Is.EqualTo(new[] { road }));
        }

        [Test]
        public void AddInside_TakesWholeRoads()
        {
            int road = Add(City, (0, 0), (50, 0), (50, 50));
            int other = Add(City, (0, 100), (50, 100), (100, 100));

            _selection.AddInside(_network, position => position.Z < 10 && position.X > 10);
            Assert.That(_selection.Points, Is.EqualTo(new[] { RoadPointId.Corner(road, 0) }));
            Assert.That(_selection.RoadIds, Is.Empty);

            _selection.Clear();
            _selection.AddInside(_network, position => position.Z < 60 || position.X < 10);
            Assert.That(_selection.RoadIds, Is.EqualTo(new[] { road }));
            Assert.That(_selection.Points, Is.EqualTo(new[] { RoadPointId.Node(_network.FindRoad(other).StartNodeId) }));
        }

        [Test]
        public void KeepType_LeavesThatTypeOnly()
        {
            int city = Add(City, (0, 0), (50, 0), (50, 50));
            int rural = Add(Rural, (50, 50), (50, 80), (90, 80));
            RoadPointId shared = RoadPointId.Node(_network.FindRoad(city).EndNodeId);
            _selection.ToggleRoad(_network, city);
            _selection.ToggleRoad(_network, rural);
            _selection.Toggle(_network, shared);
            _selection.Toggle(_network, RoadPointId.Corner(city, 0));
            _selection.Toggle(_network, RoadPointId.Corner(rural, 0));

            _selection.KeepType(_network, Rural);

            Assert.That(_selection.RoadIds, Is.EqualTo(new[] { rural }));
            Assert.That(_selection.Points, Is.EquivalentTo(new[] { shared, RoadPointId.Corner(rural, 0) }));
        }

        [Test]
        public void Prune_DropsWhatIsGoneOrRenumbered()
        {
            int gone = Add(City, (0, 0), (50, 0));
            int edited = Add(City, (0, 100), (50, 100), (50, 150), (90, 150));
            int kept = Add(City, (0, 300), (50, 300), (50, 350));
            RoadPointId end = RoadPointId.Node(_network.FindRoad(edited).EndNodeId);
            _selection.ToggleRoad(_network, gone);
            _selection.Toggle(_network, RoadPointId.Node(_network.FindRoad(gone).StartNodeId));
            _selection.Toggle(_network, end);
            _selection.Toggle(_network, RoadPointId.Corner(edited, 0));
            _selection.Toggle(_network, RoadPointId.Corner(kept, 0));

            _editor.RemoveRoad(gone);
            _editor.RemoveCorner(edited, 1);
            _selection.Prune(_network);

            Assert.That(_selection.RoadIds, Is.Empty);
            Assert.That(_selection.Points, Is.EquivalentTo(new[] { end, RoadPointId.Corner(kept, 0) }));
        }

        private int Add(string type, params (double X, double Z)[] points) =>
            _editor.AddRoad(type, points.Select(p => new Vec3(p.X, 0, p.Z)).ToArray()).RoadId;
    }
}
