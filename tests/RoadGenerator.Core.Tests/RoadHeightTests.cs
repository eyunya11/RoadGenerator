using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace RoadGenerator.Core.Tests
{
    /// <summary>高さの点が、道路の編集に付いてくること。</summary>
    public class RoadHeightTests : NetworkFixture
    {
        private int _road;

        [SetUp]
        public void SetUp()
        {
            _road = Add(City, (0, 0, 0), (200, 0, 0));
            Assert.That(SetHeights(_road, (100, 4)).Success);
        }

        [Test]
        public void WholeRoad_TakesItsHeightsAlong()
        {
            Editor.MovePoints(Ends(), new Vec3(20, 2, 5));
            AssertHeight(100, 6);
        }

        [Test]
        public void LiftingOneEnd_LiftsTheMiddleByHalf()
        {
            Editor.MovePoints(new[] { RoadPointId.Node(End(_road).Id) }, new Vec3(0, 2, 0));
            AssertHeight(100, 5);
        }

        /// <summary>端も角も高さが変わらないときは、道路の長さが変わっても、坂の形はそのまま残る。</summary>
        [Test]
        public void MovingWithoutLifting_KeepsTheHeights([Values(false, true)] bool isCorner)
        {
            Use(new RoadNetwork());
            _road = isCorner ? Add(City, (0, 0, 0), (75, 3, 0), (150, 6, 0)) : Add(City, (0, 0, 0), (150, 6, 0));
            SetHeights(_road, (17.5, 0), (132.5, 6));

            RoadPointId point = isCorner ? RoadPointId.Corner(_road, 0) : RoadPointId.Node(End(_road).Id);
            Assert.That(Editor.MovePoints(new[] { point }, isCorner ? new Vec3(0, 0, 60) : new Vec3(150, 0, 0)).Success);

            Assert.That(Road(_road).Heights.Select(h => h.Height), Is.EqualTo(new[] { 0.0, 6 }).Within(1e-9));
            RoadShape shape = Shape(_road);
            Assert.That(
                Enumerable.Range(0, 100).Min(i => shape.PointAt(i * shape.Length / 100).Position.Y),
                Is.GreaterThanOrEqualTo(-1e-9));
        }

        [Test]
        public void ExtendingAtTheStart_KeepsThePlace()
        {
            Add(City, (-50, 0, 0), (0, 0, 0));
            Assert.That(Network.Roads, Has.Count.EqualTo(1));
            AssertHeight(150, 4);
        }

        [Test]
        public void AddingAndRemovingACorner_KeepsTheHeight()
        {
            Editor.AddCorner(_road, 0, new Vec3(150, 0, 30));
            Assert.That(Road(_road).Heights.Single().Height, Is.EqualTo(4));
            Editor.RemoveCorner(_road, 0);
            AssertHeight(100, 4, 1);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void Merge_KeepsThePlaceAndTheHeight(bool isReversed)
        {
            int other = isReversed
                ? Add(City, (500, 0, 0), (300, 0, 0))
                : Add(City, (300, 0, 0), (500, 0, 0));
            SetHeights(other, (50, 3));
            Add(City, (200, 0, 0), (300, 0, 0));

            Assert.That(Network.Roads, Has.Count.EqualTo(1));
            RoadShape shape = Shape(Network.Roads[0].Id);
            (double X, double Height)[] places = Network.Roads[0].Heights
                .Select(h => (shape.PointAt(h.Distance).Position.X, h.Height)).OrderBy(p => p.X).ToArray();
            Assert.That(places.Select(p => p.Height), Is.EqualTo(new[] { 4.0, 3 }).Within(1e-6));
            Assert.That(places.Select(p => p.X), Is.EqualTo(new[] { 100.0, isReversed ? 450 : 350 }).Within(1e-6));
        }

        [Test]
        public void Branch_FollowsTheNewHeight()
        {
            int branch = Add(Rural, (50, 2, 0), (50, 2, 80));
            Assert.That(Start(branch).OnRoadId, Is.EqualTo(_road));

            SetHeights(_road, (100, 8));
            AssertAttached(Start(branch));
            Assert.That(Start(branch).Position.Y, Is.GreaterThan(3));

            Editor.MovePoints(Ends(), new Vec3(0, 1, 0));
            AssertAttached(Start(branch));
        }

        [Test]
        public void Version_GoesUpOnlyWithAHeight()
        {
            Assert.That(Network.Version, Is.EqualTo(2));

            Use(new RoadNetwork());
            int road = Add(City, (0, 0, 0), (200, 0, 0));
            Assert.That(Network.Version, Is.EqualTo(1));
            SetHeights(road);
            Assert.That(Network.Version, Is.EqualTo(1));
        }

        [Test]
        public void Reshape_MovesASharedEndAndBothRoads()
        {
            Use(new RoadNetwork());
            int first = Add(City, (0, 0, 0), (50, 0, 30), (100, 0, 0));
            int second = Add(Rural, (100, 0, 0), (150, 0, 30), (200, 0, 0));
            Vec3 joint = Shape(first).PointAt(20).Position;
            int branch = Add(City, (joint.X, 0, joint.Z), (75, 0, 90));
            Assert.That(Start(branch).OnRoadId, Is.EqualTo(first));

            var line = new RoadLine(new RoadCorner[0], new[] { new RoadHeight { Distance = 50, Height = 2 } });
            EditResult result = Editor.Reshape(
                new Dictionary<int, Vec3> { [End(first).Id] = new Vec3(100, 1, 10) },
                new Dictionary<int, RoadLine> { [first] = line, [second] = line });

            Assert.That(result.ChangedRoadIds, Is.EqualTo(new[] { first, second, branch }));
            AssertNear(End(first).Position, new Vec3(100, 1, 10));
            Assert.That(Road(first).Corners, Is.Empty);
            Assert.That(Road(second).Heights.Single().Height, Is.EqualTo(2));
            Assert.That(Road(first).Heights.Single(), Is.Not.SameAs(line.Heights[0]));
            AssertAttached(Start(branch));
        }

        [Test]
        public void Reshape_ReplacesTheOldHeights()
        {
            SetHeights(_road, (60, 2));
            AssertHeight(60, 2);

            Editor.Reshape(
                new Dictionary<int, Vec3> { [End(_road).Id] = new Vec3(200, 5, 0) },
                new Dictionary<int, RoadLine>
                {
                    [_road] = new RoadLine(new RoadCorner[0], new[] { new RoadHeight { Distance = 70, Height = 1 } }),
                });
            AssertHeight(70, 1);
        }

        [Test]
        public void Reshape_RefusesBadInput()
        {
            var none = new Dictionary<int, RoadLine>();
            AssertRefused(EditError.TooShort, () => Editor.Reshape(
                new Dictionary<int, Vec3> { [End(_road).Id] = new Vec3(0.2, 0, 0) }, none));
            AssertRefused(EditError.NotFinite, () => Editor.Reshape(
                new Dictionary<int, Vec3> { [End(_road).Id] = new Vec3(double.NaN, 0, 0) }, none));
            AssertRefused(EditError.NotFinite, () => SetHeights(_road, (double.PositiveInfinity, 1)));
            AssertRefused(EditError.NotFound, () => Editor.Reshape(
                new Dictionary<int, Vec3> { [999] = new Vec3(1, 0, 0) }, none));
        }

        private RoadPointId[] Ends() =>
            new[] { RoadPointId.Node(Start(_road).Id), RoadPointId.Node(End(_road).Id) };

        private void AssertHeight(double distance, double height, double within = 1e-6)
        {
            RoadHeight point = Road(_road).Heights.Single();
            Assert.That(point.Distance, Is.EqualTo(distance).Within(within));
            Assert.That(point.Height, Is.EqualTo(height).Within(1e-6));
        }
    }
}
