using System.Linq;
using NUnit.Framework;

namespace RoadGenerator.Core.Tests
{
    public class RoadPathTests : NetworkFixture
    {
        private RoadSelection _selection;

        [SetUp]
        public void SetUp() => _selection = new RoadSelection();

        [Test]
        public void OneRoad_IsWhole()
        {
            int road = Add(City, (0, 0, 0), (50, 0, 0), (50, 0, 50));
            _selection.SelectRoad(Network, road);
            RoadPath path = Find();

            Assert.That(path.Length, Is.EqualTo(Shape(road).Length).Within(1e-9));
            Assert.That(path.CoversWholeRoads, Is.True);
            AssertParts(path, (road, false));
        }

        [Test]
        public void TwoCorners_GiveTheRoadBetween()
        {
            int road = Add(City, (0, 0, 0), (50, 0, 0), (100, 0, 30), (150, 0, 0), (200, 0, 0));
            Select(RoadPointId.Corner(road, 2), RoadPointId.Corner(road, 0));
            RoadPath path = Find();

            AssertParts(path, (road, false));
            Assert.That(path.CoversWholeRoads, Is.False);
            Assert.That(path.Parts[0].Start, Is.EqualTo(Shape(road).Plan.Corners[0].MiddleDistance));
            Assert.That(path.Parts[0].End, Is.EqualTo(Shape(road).Plan.Corners[2].MiddleDistance));
            Assert.That(path.Length, Is.EqualTo(path.Parts[0].End - path.Parts[0].Start));
        }

        [Test]
        public void ThreeRoads_FollowTheFirstOne([Values] bool byPoints)
        {
            (int a, int b, int c) = AddThree();
            if (byPoints)
            {
                Select(RoadPointId.Node(End(c).Id), RoadPointId.Node(Start(a).Id));
            }
            else
            {
                new[] { c, a, b }.ToList().ForEach(id => _selection.ToggleRoad(Network, id));
            }

            RoadPath path = Find();
            AssertParts(path, (a, false), (b, true), (c, false));
            Assert.That(path.Length, Is.EqualTo(150).Within(1e-6));
        }

        [Test]
        public void PathFromACornerToAnotherRoad()
        {
            int a = Add(City, (0, 0, 0), (50, 0, 0), (100, 0, 30));
            int b = Add(Rural, (200, 0, 0), (150, 0, 0), (100, 0, 30));
            Select(RoadPointId.Corner(a, 0), RoadPointId.Corner(b, 0));
            RoadPath path = Find();

            AssertParts(path, (a, false), (b, true));
            Assert.That(path.Parts[0].End, Is.EqualTo(Shape(a).Length));
            Assert.That(path.Parts[1].Start, Is.EqualTo(Shape(b).Plan.Corners[0].MiddleDistance));
            Assert.That(path.Parts[1].End, Is.EqualTo(Shape(b).Length));
        }

        [Test]
        public void FewerRoadsWin_ThenTheShorter()
        {
            int far = Add(City, (0, 0, 0), (50, 0, 90), (100, 0, 0));
            int near = Add(Rural, (0, 0, 0), (50, 0, 20), (100, 0, 0));
            Add(City, (0, 0, 0), (50, 0, -1));
            Add(Rural, (50, 0, -1), (100, 0, 0));
            Select(RoadPointId.Node(Start(far).Id), RoadPointId.Node(End(far).Id));

            AssertParts(Find(), (near, false));
        }

        [Test]
        public void Loop_IsOnePart()
        {
            int road = Add(City, (0, 0, 0), (100, 0, 0), (100, 0, 100), (0, 0, 0));
            _selection.SelectRoad(Network, road);
            AssertParts(Find(), (road, false));
        }

        [Test]
        public void Selections_WithoutOneLine_AreRefused()
        {
            (int a, int b, int c) = AddThree();
            int apart = Add(City, (0, 0, 300), (50, 0, 300));
            AssertRefused(EditError.NoPath);

            Select(RoadPointId.Node(Start(a).Id));
            AssertRefused(EditError.NoPath);
            Select(RoadPointId.Node(Start(a).Id), RoadPointId.Node(End(a).Id), RoadPointId.Node(End(c).Id));
            AssertRefused(EditError.NoPath);
            Select(RoadPointId.Node(Start(a).Id), RoadPointId.Node(End(apart).Id));
            AssertRefused(EditError.NoPath);

            _selection.Clear();
            _selection.ToggleRoad(Network, a);
            _selection.ToggleRoad(Network, c);
            AssertRefused(EditError.NoPath);
            _selection.Toggle(Network, RoadPointId.Node(Start(a).Id));
            AssertRefused(EditError.NoPath);
        }

        [Test]
        public void Fork_IsRefusedByRoads_ButNotByPoints()
        {
            (int a, int b, int _) = AddThree();
            int side = Add(City, (50, 0, 0), (50, 0, 60));
            new[] { a, b, side }.ToList().ForEach(id => _selection.ToggleRoad(Network, id));
            AssertRefused(EditError.NoPath);

            Select(RoadPointId.Node(Start(a).Id), RoadPointId.Node(End(side).Id));
            AssertParts(Find(), (a, false), (side, false));
        }

        [Test]
        public void EndOnAnotherRoad_IsRefusedInTheMiddle()
        {
            Add(City, (0, 0, 0), (100, 0, 0));
            int up = Add(City, (50, 0, 0), (50, 0, 60));
            int down = Add(Rural, (50, 0, 0), (50, 0, -60));
            Assert.That(Start(up), Is.SameAs(Start(down)));
            _selection.ToggleRoad(Network, up);
            _selection.ToggleRoad(Network, down);
            AssertRefused(EditError.AttachedEnd);

            _selection.ToggleRoad(Network, down);
            AssertParts(Find(), (up, false));
        }

        /// <summary>一直線の3本。真ん中は種類が違い、向きが逆。</summary>
        private (int A, int B, int C) AddThree() => (
            Add(City, (0, 0, 0), (50, 0, 0)), Add(Rural, (100, 0, 0), (50, 0, 0)), Add(City, (100, 0, 0), (150, 0, 0)));

        private void Select(params RoadPointId[] points)
        {
            _selection.Clear();
            points.ToList().ForEach(point => _selection.Toggle(Network, point));
        }

        private RoadPath Find()
        {
            EditError error = RoadPath.TryFind(new RoadIndex(Network, Types), _selection, out RoadPath path);
            Assert.That(error, Is.EqualTo(EditError.None));
            return path;
        }

        private void AssertRefused(EditError error)
        {
            Assert.That(
                RoadPath.TryFind(new RoadIndex(Network, Types), _selection, out RoadPath path), Is.EqualTo(error));
            Assert.That(path, Is.Null);
        }

        private static void AssertParts(RoadPath path, params (int RoadId, bool IsReversed)[] parts) =>
            Assert.That(path.Parts.Select(part => (part.RoadId, part.IsReversed)), Is.EqualTo(parts));
    }
}
