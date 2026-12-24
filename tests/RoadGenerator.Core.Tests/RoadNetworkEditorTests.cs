using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text.Json;
using NUnit.Framework;

namespace RoadGenerator.Core.Tests
{
    public class RoadNetworkEditorTests
    {
        private const string City = "city-two-lane";
        private const string Rural = "rural-two-lane";

        private RoadTypeLibrary _types;
        private RoadNetwork _network;
        private RoadNetworkEditor _editor;

        [SetUp]
        public void SetUp()
        {
            _types = new RoadTypeLibrary(StandardRoadTypes.All);
            Use(new RoadNetwork());
        }

        [Test]
        public void ContinuingARoad_MergesIntoOne()
        {
            int first = Add(City, (0, 0), (50, 0));
            EditResult result = _editor.AddRoad(City, Points((50, 0), (50, 50)));

            Assert.That(result.RoadId, Is.EqualTo(first));
            Assert.That(result.ChangedRoadIds, Is.EqualTo(new[] { first }));
            Road road = _network.Roads.Single();
            Assert.That(road.Corners.Single().Mode, Is.EqualTo(CornerMode.Largest));
            Assert.That(Shape(first).Length, Is.EqualTo(78.539816).Within(1e-6));
            Assert.That(_network.Nodes, Has.Count.EqualTo(2));
        }

        [Test]
        public void NextIdThatWentBack_DoesNotReuseIds()
        {
            Add(City, (0, 0), (50, 0));
            _network.NextId = 1;
            Use(_network);
            Add(City, (0, 100), (50, 100));

            int[] ids = _network.Nodes.Select(n => n.Id).Concat(_network.Roads.Select(r => r.Id)).ToArray();
            Assert.That(ids, Has.Length.EqualTo(6));
            Assert.That(ids, Is.Unique);
        }

        [Test]
        public void NewerNetwork_IsNotTouchedByTheEditor()
        {
            Add(City, (0, 0), (50, 0));
            _network.NextId = 1;
            _network.Version = RoadNetwork.CurrentVersion + 1;
            Use(_network);

            Assert.That(_network.NextId, Is.EqualTo(1));
        }

        [Test]
        public void ChangedRoadIds_CollectsEveryEdit()
        {
            int first = Add(City, (0, 0), (50, 0));
            int second = Add(City, (0, 100), (50, 100));
            Use(_network);
            Assert.That(_editor.ChangedRoadIds, Is.Empty);

            _editor.RemoveRoad(first);
            _editor.MoveNode(_network.FindRoad(second).EndNodeId, new Vec3(80, 0, 100));
            _editor.RemoveRoad(99);

            Assert.That(_editor.ChangedRoadIds, Is.EquivalentTo(new[] { first, second }));
        }

        [Test]
        public void AddRoad_KeepsTheGivenCorners()
        {
            var corner = new RoadCorner { Position = new Vec3(50, 0, 0), Mode = CornerMode.Fixed, Radius = 10 };
            EditResult result = _editor.AddRoad(City, new Vec3(0, 0, 0), new[] { corner }, new Vec3(50, 0, 50));
            corner.Radius = 99;

            RoadCorner added = _network.FindRoad(result.RoadId).Corners.Single();
            Assert.That(added.Mode, Is.EqualTo(CornerMode.Fixed));
            Assert.That(added.Radius, Is.EqualTo(10));
            Assert.That(Shape(result.RoadId).Plan.Corners.Single().Radius, Is.EqualTo(10).Within(1e-9));
        }

        [TestCase(0)]
        [TestCase(50)]
        public void AddRoad_DropsACornerOnTheEnd(double x)
        {
            var corner = new RoadCorner { Position = new Vec3(x, 0, 0) };
            EditResult result = _editor.AddRoad(City, new Vec3(0, 0, 0), new[] { corner }, new Vec3(50, 0, 0));

            Assert.That(_network.FindRoad(result.RoadId).Corners, Is.Empty);
        }

        [Test]
        public void AddRoad_KeepsACornerThatPassesTheEndEarlier()
        {
            EditResult result = _editor.AddRoad(
                City, Points((0, 0), (50, 0), (100, 0), (100, 50), (50, 50), (50, 0)));

            Assert.That(_network.FindRoad(result.RoadId).Corners, Has.Count.EqualTo(4));
        }

        [Test]
        public void AddRoad_RefusesABrokenCorner()
        {
            string before = ToJson(_network);
            var corner = new RoadCorner { Position = new Vec3(50, 0, 0), Radius = double.NaN };
            EditResult result = _editor.AddRoad(City, new Vec3(0, 0, 0), new[] { corner }, new Vec3(50, 0, 50));

            Assert.That(result.Error, Is.EqualTo(EditError.NotFinite));
            Assert.That(ToJson(_network), Is.EqualTo(before));
        }

        [Test]
        public void RoadWithoutACollider_IsNotMerged()
        {
            int first = Add(City, (0, 0), (50, 0));
            _network.FindRoad(first).HasCollider = false;
            int second = Add(City, (50, 0), (100, 0));

            Assert.That(_network.Roads, Has.Count.EqualTo(2));
            Assert.That(Start(second).Id, Is.EqualTo(End(first).Id));
            Assert.That(_network.FindRoad(first).HasCollider, Is.False);
        }

        [Test]
        public void ConnectingTwoRoads_MergesAllThree()
        {
            int first = Add(City, (0, 0), (50, 0));
            int second = Add(City, (50, 80), (120, 80));
            EditResult result = _editor.AddRoad(City, Points((50, 80), (50, 0)));

            Assert.That(result.RoadId, Is.EqualTo(first));
            Assert.That(result.ChangedRoadIds, Is.EqualTo(new[] { first, second }));
            Assert.That(_network.Roads.Single().Corners.Select(c => (c.Position.X, c.Position.Z)),
                Is.EqualTo(new[] { (50.0, 0.0), (50.0, 80.0) }));
            Assert.That(End(first).Position.X, Is.EqualTo(120));
        }

        [Test]
        public void DifferentTypes_ShareTheNode()
        {
            int first = Add(City, (0, 0), (50, 0));
            int second = Add(Rural, (50, 0), (50, 50));

            Assert.That(End(first).Id, Is.EqualTo(Start(second).Id));

            EditResult result = _editor.MoveNode(End(first).Id, new Vec3(60, 1, 5));

            Assert.That(result.ChangedRoadIds, Is.EqualTo(new[] { first, second }));
            Assert.That(Shape(first).PointAt(1000).Position.X, Is.EqualTo(60).Within(1e-9));
            Assert.That(Shape(second).PointAt(0).Position.Y, Is.EqualTo(1).Within(1e-9));
        }

        [Test]
        public void ThirdRoad_KeepsAllThree()
        {
            Add(City, (0, 0), (50, 0));
            Add(Rural, (50, 0), (50, 50));
            Add(City, (50, 0), (100, 0));

            Assert.That(_network.Roads, Has.Count.EqualTo(3));
            Assert.That(_network.Nodes, Has.Count.EqualTo(4));
        }

        [Test]
        public void Branch_AttachesToTheMiddle()
        {
            int main = Add(City, (0, 0), (100, 0));
            int branch = Add(City, (40, 0), (40, 50));

            Assert.That(_network.Roads, Has.Count.EqualTo(2));
            Assert.That(_network.FindRoad(main).Corners, Is.Empty);
            Assert.That(Start(branch).OnRoadId, Is.EqualTo(main));
            Assert.That(Start(branch).OnRoadDistance, Is.EqualTo(40).Within(1e-9));
        }

        [Test]
        public void BranchOnTheOtherSide_DoesNotMergeAcrossTheRoad()
        {
            int main = Add(Rural, (0, 0), (100, 0));
            int up = Add(City, (40, 0), (40, 50));
            int down = Add(City, (40, 0), (40, -50));

            Assert.That(_network.Roads, Has.Count.EqualTo(3));
            Assert.That(Start(down).Id, Is.EqualTo(Start(up).Id));
            Assert.That(Start(down).OnRoadId, Is.EqualTo(main));
        }

        [Test]
        public void RoadAbove_IsNotConnected()
        {
            Add(City, (0, 0), (100, 0));
            _editor.AddRoad(City, new[] { new Vec3(40, 6, 0), new Vec3(40, 6, 50) });
            _editor.AddRoad(City, new[] { new Vec3(100, 6, 0), new Vec3(150, 6, 0) });

            Assert.That(_network.Roads, Has.Count.EqualTo(3));
            Assert.That(_network.Nodes, Has.Count.EqualTo(6));
            Assert.That(_network.Nodes.All(n => n.OnRoadId == 0));
        }

        [Test]
        public void Branch_FollowsTheRoad()
        {
            int main = Add(City, (0, 0), (100, 0));
            int branch = Add(City, (40, 0), (40, 50));
            EditResult result = _editor.MoveNode(End(main).Id, new Vec3(100, 8, 20));

            AssertAttached(Start(branch));
            Assert.That(Start(branch).Position.Z, Is.GreaterThan(5));
            Assert.That(Start(branch).Position.Y, Is.GreaterThan(1));
            Assert.That(result.ChangedRoadIds, Is.EqualTo(new[] { main, branch }));
        }

        [Test]
        public void UntouchedBranch_IsNotReported()
        {
            int main = Add(City, (0, 0), (50, 0), (50, 200));
            Add(City, (50, 190), (90, 190));
            _editor.SetCorner(main, 0, new RoadCorner
            {
                Position = new Vec3(50, 0, 0), Mode = CornerMode.Fixed, Radius = 20,
            });
            EditResult result = _editor.SetCorner(main, 0, new RoadCorner
            {
                Position = new Vec3(50, 0, 0), Mode = CornerMode.Fixed, Radius = 30,
            });

            Assert.That(result.ChangedRoadIds, Is.EqualTo(new[] { main }));
            AssertAttached(_network.Nodes.Single(n => n.OnRoadId == main));
        }

        [Test]
        public void RemoveRoad_LeavesTheBranch()
        {
            int main = Add(City, (0, 0), (100, 0));
            int branch = Add(City, (40, 0), (40, 50));
            EditResult result = _editor.RemoveRoad(main);

            Assert.That(result.ChangedRoadIds, Does.Contain(main));
            Assert.That(_network.Roads.Single().Id, Is.EqualTo(branch));
            Assert.That(_network.Nodes, Has.Count.EqualTo(2));
            Assert.That(Start(branch).OnRoadId, Is.Zero);
            Assert.That(Start(branch).Position.X, Is.EqualTo(40));
        }

        [Test]
        public void BranchOfABranch_Follows()
        {
            int main = Add(City, (0, 0), (100, 0));
            int branch = Add(City, (40, 0), (40, 50));
            int twig = Add(City, (40, 20), (80, 20));
            EditResult result = _editor.MoveNode(End(main).Id, new Vec3(100, 0, 40));

            Assert.That(result.ChangedRoadIds, Is.EqualTo(new[] { main, branch, twig }));
            AssertAttached(Start(branch));
            AssertAttached(Start(twig));
        }

        [Test]
        public void BranchOnTwoRoads_FollowsBothInOrder()
        {
            // 横道は、本線と枝道の両方に付く。番号は枝道より小さいので、番号順に直すと枝道の動きを取りこぼす。
            int main = Add(City, (0, 0), (100, 0));
            int link = Add(Rural, (70, 0), (40, 60));
            int branch = Add(City, (40, 0), (40, 90));
            _editor.Detach(End(link).Id, link);
            RoadNode node = End(link);
            node.OnRoadId = branch;
            node.OnRoadDistance = 60;
            int twig = Add(Rural, (55, 30), (95, 30));

            _editor.MoveNode(End(main).Id, new Vec3(100, 0, 40));

            AssertAttached(Start(link));
            AssertAttached(End(link));
            AssertAttached(Start(branch));
            AssertAttached(Start(twig));
        }

        [Test]
        public void RoadsAttachedToEachOther_DoNotLoopForever()
        {
            int first = Add(City, (0, 0), (100, 0));
            int second = Add(City, (50, 0), (50, 80), (100, 80));
            RoadNode node = End(first);
            node.OnRoadId = second;
            node.OnRoadDistance = 60;

            var watch = Stopwatch.StartNew();
            EditResult result = _editor.MoveNode(Start(first).Id, new Vec3(0, 0, 30));

            Assert.That(watch.ElapsedMilliseconds, Is.LessThan(1000));
            Assert.That(result.ChangedRoadIds, Is.EqualTo(new[] { first, second }));
        }

        [Test]
        public void Loop_CanBeMadeAndMoved()
        {
            int first = Add(City, (0, 0), (60, 0), (60, 60));
            EditResult closed = _editor.AddRoad(City, Points((60, 60), (0, 60), (0, 0)));

            Road road = _network.Roads.Single();
            Assert.That(closed.RoadId, Is.EqualTo(first));
            Assert.That(road.StartNodeId, Is.EqualTo(road.EndNodeId));
            Assert.That(road.Corners, Has.Count.EqualTo(3));

            var watch = Stopwatch.StartNew();
            Assert.That(_editor.MoveNode(road.StartNodeId, new Vec3(-10, 0, -10)).Success);
            Assert.That(watch.ElapsedMilliseconds, Is.LessThan(1000));
            PlanAssert.IsConnected(Shape(first).Plan);
        }

        [Test]
        public void ContinuingIntoItself_AttachesToTheSameRoad()
        {
            int road = Add(City, (0, 0), (100, 0));
            EditResult result = _editor.AddRoad(City, Points((100, 0), (100, 50), (30, 50), (30, 0)));

            Assert.That(result.RoadId, Is.EqualTo(road));
            Assert.That(End(road).OnRoadId, Is.EqualTo(road));
            Assert.That(_editor.MoveNode(Start(road).Id, new Vec3(0, 0, -5)).Success);
        }

        [Test]
        public void SelfAttachedEnd_FollowsTheRoad([Values] bool inOneStroke)
        {
            int road = inOneStroke
                ? Add(City, (0, 0), (100, 0), (100, 50), (30, 50), (30, 0))
                : Add(City, (0, 0), (100, 0));
            if (!inOneStroke)
            {
                Add(City, (100, 0), (100, 50), (30, 50), (30, 0));
            }

            Assert.That(End(road).OnRoadId, Is.EqualTo(road));
            Assert.That(End(road).OnRoadDistance, Is.EqualTo(30).Within(1e-6));

            _editor.MoveNode(Start(road).Id, new Vec3(0, 0, -30));
            AssertAttached(End(road));
            Assert.That(End(road).OnRoadDistance, Is.InRange(20, 50));

            _editor.MoveNode(End(road).Id, new Vec3(45, 0, -15));
            AssertAttached(End(road));
            Assert.That(End(road).Position.X, Is.EqualTo(45).Within(3));
        }

        [Test]
        public void SelfAttachedEnd_TakesTheOtherRoadAlong()
        {
            int road = Add(City, (0, 0), (100, 0), (100, 50), (30, 50), (30, 0));
            int other = Add(Rural, (30, 0), (30, -80));
            Assert.That(Start(other).Id, Is.EqualTo(End(road).Id));

            EditResult result = _editor.MoveNode(Start(road).Id, new Vec3(0, 0, -30));

            Assert.That(result.ChangedRoadIds, Does.Contain(other));
            AssertAttached(End(road));
        }

        [Test]
        public void SelfAttachedEnd_IsReleased_WhenNothingIsLeftToHoldIt()
        {
            int road = Add(City, (0, 0), (100, 0), (100, 50), (30, 50), (30, 0));
            for (int i = 0; i < 3; i++)
            {
                Assert.That(_editor.RemoveCorner(road, 0).Success, Is.True);
            }

            Assert.That(End(road).OnRoadId, Is.Zero);
            Assert.That(End(road).OnRoadDistance, Is.Zero);
        }

        [Test]
        public void BranchOnTheUpperDeck_StaysThere()
        {
            _editor.AddRoad(City, new[]
            {
                new Vec3(0, 0, 0), new Vec3(200, 0, 0), new Vec3(200, 6, 100), new Vec3(100, 6, 100),
                new Vec3(100, 6, -100),
            });
            Road main = _network.Roads.Single();
            _editor.AddRoad(Rural, new[] { new Vec3(100, 6, -3), new Vec3(60, 6, -3) });
            RoadNode node = _network.Nodes.Single(n => n.OnRoadId == main.Id);
            Assert.That(node.OnRoadDistance, Is.GreaterThan(300));

            _editor.MoveNode(main.EndNodeId, new Vec3(108, 6, -100));

            AssertAttached(node);
            Assert.That(node.Position.Y, Is.EqualTo(6).Within(0.01));
        }

        [TestCase(0, 100)]
        [TestCase(-100, 0)]
        [TestCase(-60, -80)]
        public void TurningARoad_KeepsRangesAndBranches(double x, double z)
        {
            int road = Add(Rural, (0, 0), (100, 0));
            int branch = Add(City, (50, 0), (50, 40));
            _network.FindRoad(road).Ranges.Add(new RoadRange { Kind = RangeKind.CenterLine, Start = 40, End = 60 });

            _editor.MoveNode(End(road).Id, new Vec3(x, 0, z));

            AssertRange(_network.FindRoad(road).Ranges.Single(), 40, 60);
            AssertAttached(Start(branch));
            Assert.That(Start(branch).OnRoadDistance, Is.EqualTo(50).Within(1e-6));

            _editor.MoveNode(End(road).Id, new Vec3(100, 0, 0));

            AssertRange(_network.FindRoad(road).Ranges.Single(), 40, 60);
            Assert.That((Start(branch).Position - new Vec3(50, 0, 0)).Length, Is.LessThan(1e-6));
        }

        [Test]
        public void ExtendingARoad_LeavesRangesAndBranchesInPlace([Values] bool atStart)
        {
            int road = Add(Rural, (0, 0), (100, 0));
            int branch = Add(City, (70, 0), (70, 40));
            _network.FindRoad(road).Ranges.Add(new RoadRange { Kind = RangeKind.CenterLine, Start = 20, End = 30 });

            RoadNode end = atStart ? Start(road) : End(road);
            _editor.MoveNode(end.Id, new Vec3(atStart ? -80 : 180, 0, 0));

            double added = atStart ? 80 : 0;
            AssertRange(_network.FindRoad(road).Ranges.Single(), 20 + added, 30 + added);
            Assert.That((Start(branch).Position - new Vec3(70, 0, 0)).Length, Is.LessThan(1e-6));
        }

        [Test]
        public void ShorteningARoad_SqueezesOnlyTheFarHalf()
        {
            int road = Add(Rural, (0, 0), (100, 0));
            foreach ((double start, double end) in new[] { (5.0, 15.0), (50.0, 60.0), (85.0, 95.0) })
            {
                _network.FindRoad(road).Ranges.Add(
                    new RoadRange { Kind = RangeKind.CenterLine, Start = start, End = end });
            }

            _editor.MoveNode(End(road).Id, new Vec3(40, 0, 0));

            List<RoadRange> ranges = _network.FindRoad(road).Ranges;
            AssertRange(ranges[0], 5, 15);
            AssertRange(ranges[1], 27.5, 30);
            AssertRange(ranges[2], 36.25, 38.75);
        }

        [Test]
        public void MovingACorner_NeverErasesRanges()
        {
            int road = Add(City, (0, 0), (100, 0), (100, 100), (200, 100));
            double length = Shape(road).Length;
            for (double start = 0; start < length - 5; start += 5)
            {
                _network.FindRoad(road).Ranges.Add(
                    new RoadRange { Kind = RangeKind.NoKerb, Start = start, End = start + 5 });
            }

            foreach ((double x, double z) in new[] { (100.0, 60.0), (20.0, 10.0), (90.0, 90.0), (-50.0, 40.0) })
            {
                RoadNetwork copy = _network.Clone();
                new RoadNetworkEditor(copy, _types).MoveCorner(road, 0, new Vec3(x, 0, z));

                List<RoadRange> ranges = copy.FindRoad(road).Ranges;
                Assert.That(ranges.Select(r => r.End - r.Start), Has.All.GreaterThan(0.1), $"({x}, {z})");
                Assert.That(ranges.Select(r => r.Start), Is.Ordered, $"({x}, {z})");
            }
        }

        [Test]
        public void AddingAndRemovingACorner_KeepsRanges()
        {
            int road = Add(Rural, (0, 0), (100, 0));
            _network.FindRoad(road).Ranges.Add(new RoadRange { Kind = RangeKind.CenterLine, Start = 40, End = 60 });

            _editor.AddCorner(road, 0, new Vec3(80, 0, 0));
            AssertRange(_network.FindRoad(road).Ranges.Single(), 40, 60);

            _editor.MoveCorner(road, 0, new Vec3(50, 0, 80));
            _editor.RemoveCorner(road, 0);
            RoadRange range = _network.FindRoad(road).Ranges.Single();
            Assert.That(range.End - range.Start, Is.GreaterThan(5));
        }

        [Test]
        public void RoadBetweenTwoPlacesOfOneRoad_DoesNotShrinkToNothing()
        {
            int road = Add(Rural, (0, 0), (100, 0));
            int detour = Add(City, (30, 0), (30, 30), (70, 30), (70, 0));
            for (int i = 0; i < 2; i++)
            {
                _editor.RemoveCorner(detour, 0);
            }

            _editor.MoveNode(End(road).Id, new Vec3(0, 0, 100));

            Assert.That(Shape(detour).Length, Is.EqualTo(40).Within(1e-6));
        }

        [Test]
        public void Range_DoesNotJumpToACrossingPart()
        {
            int road = Add("residential", (0, 0), (200, 0), (200, 100), (100, 100), (100, -100));
            _network.FindRoad(road).Ranges.Add(new RoadRange { Kind = RangeKind.CenterLine, Start = 60, End = 99 });
            _editor.MoveNode(Start(road).Id, new Vec3(0, 0, 3));

            RoadRange range = _network.FindRoad(road).Ranges.Single();
            Assert.That(range.Start, Is.EqualTo(60).Within(0.5));
            Assert.That(range.End, Is.EqualTo(99).Within(0.5));
        }

        [Test]
        public void DrawingTheSameRoadTwice_KeepsTheFirst()
        {
            int first = Add(City, (0, 0), (100, 0));
            int second = Add(City, (0, 0), (100, 0));

            Assert.That(second, Is.Not.EqualTo(first));
            Assert.That(Shape(first).Length, Is.EqualTo(100).Within(1e-9));
            Assert.That(Start(second).Id, Is.EqualTo(Start(first).Id));
        }

        [Test]
        public void Merge_ConvertsRangesOfAReversedRoad()
        {
            int first = Add(City, (0, 0), (50, 0));
            int second = Add(City, (50, 50), (50, 0.5));
            _network.FindRoad(second).Ranges.Add(
                new RoadRange { Kind = RangeKind.NoSidewalk, Side = RoadSide.Left, Start = 0, End = 20 });
            _network.FindRoad(first).Ranges.Add(
                new RoadRange { Kind = RangeKind.NoKerb, Side = RoadSide.Right, Start = 0, End = 12 });
            Vec2 edge = Shape(second).Plan.PointAt(20).Position;
            Add(City, (50, 0.5), (50, 0));

            Road road = _network.Roads.Single();
            RoadShape shape = Shape(first);
            RoadRange kerb = road.Ranges.Single(r => r.Kind == RangeKind.NoKerb);
            RoadRange sidewalk = road.Ranges.Single(r => r.Kind == RangeKind.NoSidewalk);
            Assert.That(kerb.Side, Is.EqualTo(RoadSide.Right));
            Assert.That(kerb.Start, Is.EqualTo(0));
            Assert.That(sidewalk.Side, Is.EqualTo(RoadSide.Right));
            Assert.That(sidewalk.End, Is.EqualTo(shape.Length).Within(1e-6));
            Assert.That(sidewalk.Start, Is.EqualTo(shape.Plan.Nearest(edge).Distance).Within(0.05));
        }

        [Test]
        public void Ranges_FollowTheRoad()
        {
            int road = Add(City, (0, 0), (100, 0));
            _network.FindRoad(road).Ranges.Add(new RoadRange { Kind = RangeKind.NoKerb, Start = 20, End = 40 });
            _network.FindRoad(road).Ranges.Add(new RoadRange { Kind = RangeKind.NoSidewalk, Start = 60, End = 100 });
            _editor.MoveNode(Start(road).Id, new Vec3(-50, 0, 0));
            _editor.MoveNode(End(road).Id, new Vec3(130, 0, 0));

            List<RoadRange> ranges = _network.FindRoad(road).Ranges;
            Assert.That(ranges[0].Start, Is.EqualTo(70).Within(1e-6));
            Assert.That(ranges[0].End, Is.EqualTo(90).Within(1e-6));
            Assert.That(ranges[1].Start, Is.EqualTo(110).Within(1e-6));
            Assert.That(ranges[1].End, Is.EqualTo(180).Within(1e-6));
        }

        [Test]
        public void AttachedNode_SlidesAlongTheRoad_UntilDetached()
        {
            Add(City, (0, 0), (100, 0));
            int branch = Add(City, (40, 0), (40, 50));
            _editor.MoveNode(Start(branch).Id, new Vec3(60, 0, 30));

            Assert.That(Start(branch).Position.X, Is.EqualTo(60).Within(1e-9));
            Assert.That(Start(branch).Position.Z, Is.EqualTo(0).Within(1e-9));
            Assert.That(Start(branch).OnRoadDistance, Is.EqualTo(60).Within(1e-9));

            _editor.Detach(Start(branch).Id, branch);
            _editor.MoveNode(Start(branch).Id, new Vec3(60, 0, 30));

            Assert.That(Start(branch).OnRoadId, Is.Zero);
            Assert.That(Start(branch).Position.Z, Is.EqualTo(30));
        }

        [Test]
        public void Detach_SeparatesOnlyThatRoad()
        {
            int first = Add(City, (0, 0), (50, 0));
            int second = Add(Rural, (50, 0), (50, 50));
            int shared = End(first).Id;

            Assert.That(_editor.Detach(shared, second).Success);
            Assert.That(End(first).Id, Is.EqualTo(shared));
            Assert.That(Start(second).Id, Is.Not.EqualTo(shared));
            Assert.That(Start(second).Position.X, Is.EqualTo(50));
        }

        [Test]
        public void MovePoints_TakesBranchesAndRangesAlong()
        {
            int main = Add(City, (0, 0), (100, 0), (120, 20));
            int branch = Add(City, (30, 0), (30, -40));
            _network.FindRoad(main).Ranges.Add(new RoadRange { Kind = RangeKind.NoSidewalk, Start = 10, End = 20 });

            EditResult result = _editor.MovePoints(PointsOf(main), new Vec3(20, 0, 0));

            Assert.That(result.ChangedRoadIds, Is.EqualTo(new[] { main, branch }));
            Assert.That((Start(branch).Position - new Vec3(50, 0, 0)).Length, Is.LessThan(1e-6));
            Assert.That(Start(branch).OnRoadDistance, Is.EqualTo(30).Within(1e-6));
            Assert.That(End(branch).Position, Is.EqualTo(new Vec3(30, 0, -40)));
            AssertRange(_network.FindRoad(main).Ranges.Single(), 10, 20);
        }

        [Test]
        public void MovePoints_MovesARoadTogetherWithItsBranch()
        {
            int main = Add(City, (0, 0), (100, 0));
            int branch = Add(City, (30, 0), (30, -40));

            _editor.MovePoints(PointsOf(main).Concat(PointsOf(branch)).ToArray(), new Vec3(20, 1, 5));

            Assert.That((Start(branch).Position - new Vec3(50, 1, 5)).Length, Is.LessThan(1e-6));
            Assert.That((End(branch).Position - new Vec3(50, 1, -35)).Length, Is.LessThan(1e-6));
            AssertAttached(Start(branch));
        }

        [Test]
        public void MovePoints_MovesBranchesOfARoadBetweenTwoRoads()
        {
            int near = Add(City, (0, 0), (100, 0));
            int far = Add(City, (0, 80), (100, 80));
            int between = Add(City, (50, 0), (50, 80));
            int branch = Add(City, (50, 40), (90, 40));
            Assert.That(Start(branch).OnRoadId, Is.EqualTo(between));

            RoadPointId[] all = new[] { near, far, between, branch }.SelectMany(PointsOf).ToArray();
            _editor.MovePoints(all, new Vec3(0, 0, 10));

            Assert.That((Start(branch).Position - new Vec3(50, 0, 50)).Length, Is.LessThan(1e-6));
            Assert.That(Start(branch).OnRoadDistance, Is.EqualTo(40).Within(1e-6));
            Assert.That((End(branch).Position - new Vec3(90, 0, 50)).Length, Is.LessThan(1e-6));
        }

        [Test]
        public void MovePoints_MovesASelfAttachedRoadWithoutChangingItsShape()
        {
            int road = Add(City, (0, 0), (100, 0), (100, 50), (50, 50), (50, 0));
            Assert.That(End(road).OnRoadId, Is.EqualTo(road));
            double length = Shape(road).Length;
            Vec3 end = End(road).Position;

            _editor.MovePoints(PointsOf(road), new Vec3(300, 0, 200));

            Assert.That(Shape(road).Length, Is.EqualTo(length).Within(1e-6));
            Assert.That((End(road).Position - (end + new Vec3(300, 0, 200))).Length, Is.LessThan(1e-6));
        }

        [Test]
        public void MovePoints_ReportsEveryRoadAtTheNode()
        {
            int first = Add(City, (0, 0), (50, 0));
            int second = Add(Rural, (50, 0), (100, 0));

            EditResult result = _editor.MovePoints(new[] { RoadPointId.Node(End(first).Id) }, new Vec3(0, 0, 10));

            Assert.That(result.ChangedRoadIds, Is.EqualTo(new[] { first, second }));
        }

        [TestCase(5, 0, 3, 35)]
        [TestCase(0, 1, 0, 30)]
        public void MovePoints_KeepsABranchOnItsRoad(double x, double y, double z, double expected)
        {
            Add(City, (0, 0), (100, 0));
            int branch = Add(City, (30, 0), (30, -40));

            _editor.MovePoints(new[] { RoadPointId.Node(Start(branch).Id) }, new Vec3(x, y, z));

            Assert.That((Start(branch).Position - new Vec3(expected, 0, 0)).Length, Is.LessThan(1e-6));
        }

        private static IEnumerable<TestCaseData> BadMoves()
        {
            yield return Bad("短すぎる", EditError.TooShort, new Vec3(-49.9, 0, 0), RoadPointId.Node(2));
            yield return Bad("無い角", EditError.NotFound, new Vec3(1, 0, 0), RoadPointId.Node(2), RoadPointId.Corner(3, 0));
            yield return Bad("無い点", EditError.NotFound, new Vec3(1, 0, 0), RoadPointId.Node(99));
            yield return Bad("点なし", EditError.NotFound, new Vec3(1, 0, 0));
            yield return Bad("数値でない", EditError.NotFinite, new Vec3(double.NaN, 0, 0), RoadPointId.Node(2));

            TestCaseData Bad(string name, EditError error, Vec3 offset, params RoadPointId[] points) =>
                new TestCaseData(error, offset, points).SetArgDisplayNames(name);
        }

        [TestCaseSource(nameof(BadMoves))]
        public void BadMoves_ChangeNothing(EditError error, Vec3 offset, RoadPointId[] points)
        {
            int road = Add(City, (0, 0), (50, 0));
            Assert.That((Start(road).Id, End(road).Id, road), Is.EqualTo((1, 2, 3)));
            string before = ToJson(_network);

            Assert.That(_editor.MovePoints(points, offset).Error, Is.EqualTo(error));
            Assert.That(ToJson(_network), Is.EqualTo(before));
        }

        [TestCase(City, 1)]
        [TestCase(Rural, 2)]
        public void JoinEnd_ConnectsToAnotherEnd(string type, int roads)
        {
            int first = Add(City, (0, 0), (50, 0));
            Add(type, (80, 0), (130, 0));
            _editor.MoveNode(End(first).Id, new Vec3(80, 0, 0));

            EditResult result = _editor.JoinEnd(End(first).Id);

            Assert.That(result.RoadId, Is.EqualTo(first));
            Assert.That(_network.Roads, Has.Count.EqualTo(roads));
            Assert.That(_network.Nodes, Has.Count.EqualTo(roads + 1));
            Assert.That(_network.Roads.Sum(road => road.Corners.Count), Is.EqualTo(2 - roads));
            Assert.That(result.ChangedRoadIds, Has.Count.EqualTo(3 - roads));
        }

        [Test]
        public void JoinEnd_AttachesToTheMiddleOfAnotherRoad()
        {
            int main = Add(City, (0, 0), (100, 0));
            int branch = Add(City, (30, 40), (30, 20));
            _editor.MoveNode(End(branch).Id, new Vec3(30, 0, 0));

            EditResult result = _editor.JoinEnd(End(branch).Id);

            Assert.That(result.RoadId, Is.EqualTo(branch));
            Assert.That(End(branch).OnRoadId, Is.EqualTo(main));
            Assert.That(End(branch).OnRoadDistance, Is.EqualTo(30).Within(1e-6));
        }

        [Test]
        public void JoinEnd_ClosesALoop()
        {
            int road = Add(City, (0, 0), (100, 0), (100, 100), (0, 100));
            _editor.MoveNode(End(road).Id, new Vec3(0, 0, 0));

            Assert.That(_editor.JoinEnd(End(road).Id).RoadId, Is.EqualTo(road));
            Assert.That(Start(road).Id, Is.EqualTo(End(road).Id));
            Assert.That(_network.Nodes, Has.Count.EqualTo(1));
        }

        [Test]
        public void JoinEnd_IgnoresAnEndAtAnotherHeight()
        {
            int first = Add(City, (0, 0), (50, 0));
            Add(City, (80, 0), (130, 0));
            _editor.MoveNode(End(first).Id, new Vec3(80, 1, 0));
            string before = ToJson(_network);

            EditResult result = _editor.JoinEnd(End(first).Id);

            Assert.That(result.Success);
            Assert.That(result.ChangedRoadIds, Is.Empty);
            Assert.That(ToJson(_network), Is.EqualTo(before));
        }

        [Test]
        public void Corners_CanBeEdited()
        {
            int road = Add(City, (0, 0), (100, 0));

            Assert.That(_editor.AddCorner(road, 0, new Vec3(50, 0, 30)).Success);
            Assert.That(_editor.AddCorner(road, 1, new Vec3(80, 0, 30)).Success);
            Assert.That(_editor.MoveCorner(road, 1, new Vec3(80, 0, 40)).Success);
            Assert.That(_editor.RemoveCorner(road, 0).Success);
            Assert.That(_network.FindRoad(road).Corners.Single().Position.Z, Is.EqualTo(40));

            var corner = new RoadCorner { Position = new Vec3(70, 0, 40), Mode = CornerMode.Fixed, Radius = 20 };
            Assert.That(_editor.SetCorner(road, 0, corner).Success);
            corner.Radius = 99;
            Assert.That(_network.FindRoad(road).Corners.Single().Radius, Is.EqualTo(20));
            Assert.That(Shape(road).Plan.Corners.Single().Radius, Is.EqualTo(20).Within(1e-6));
        }

        [Test]
        public void SetType_ChangesTheType()
        {
            int road = Add(City, (0, 0), (100, 0));

            Assert.That(_editor.SetType(road, Rural).ChangedRoadIds, Is.EqualTo(new[] { road }));
            Assert.That(_network.FindRoad(road).TypeId, Is.EqualTo(Rural));
        }

        private static IEnumerable<TestCaseData> BadEdits()
        {
            yield return Case("数値でない点", EditError.NotFinite,
                (e, n) => e.AddRoad(City, Points((0, 200), (double.NaN, 200))));
            yield return Case("無限大の点", EditError.NotFinite,
                (e, n) => e.AddRoad(City, Points((0, 200), (double.PositiveInfinity, 200))));
            yield return Case("短い道路", EditError.TooShort, (e, n) => e.AddRoad(City, Points((0, 200), (0.3, 200))));
            yield return Case("点が1つ", EditError.TooShort, (e, n) => e.AddRoad(City, Points((0, 200))));
            yield return Case("知らない種類で引く", EditError.UnknownType,
                (e, n) => e.AddRoad("none", Points((0, 200), (50, 200))));
            yield return Case("知らない種類にする", EditError.UnknownType, (e, n) => e.SetType(n.Roads[0].Id, "none"));
            yield return Case("ない道路を消す", EditError.NotFound, (e, n) => e.RemoveRoad(999));
            yield return Case("ない点を動かす", EditError.NotFound, (e, n) => e.MoveNode(999, new Vec3(0, 0, 0)));
            yield return Case("点を数値でない所へ", EditError.NotFinite,
                (e, n) => e.MoveNode(n.Nodes[0].Id, new Vec3(0, double.NaN, 0)));
            yield return Case("端を重ねる", EditError.TooShort,
                (e, n) => e.MoveNode(n.Roads[1].StartNodeId, new Vec3(200, 0, 50.1)));
            yield return Case("つながっていない点を離す", EditError.NotFound,
                (e, n) => e.Detach(n.Roads[1].StartNodeId, n.Roads[0].Id));
            yield return Case("ない角", EditError.NotFound,
                (e, n) => e.MoveCorner(n.Roads[0].Id, 5, new Vec3(0, 0, 0)));
            yield return Case("ない場所に角を足す", EditError.NotFound,
                (e, n) => e.AddCorner(n.Roads[0].Id, 5, new Vec3(0, 0, 0)));
            yield return Case("数値でない角", EditError.NotFinite,
                (e, n) => e.AddCorner(n.Roads[0].Id, 0, new Vec3(double.NaN, 0, 0)));
            yield return Case("数値でない半径", EditError.NotFinite, (e, n) => e.SetCorner(
                n.Roads[0].Id, 0, new RoadCorner { Mode = CornerMode.Fixed, Radius = double.NaN }));

            TestCaseData Case(string name, EditError error, Func<RoadNetworkEditor, RoadNetwork, EditResult> edit) =>
                new TestCaseData(error, edit).SetName(name);
        }

        [TestCaseSource(nameof(BadEdits))]
        public void BadEdits_ChangeNothing(EditError error, Func<RoadNetworkEditor, RoadNetwork, EditResult> edit)
        {
            Add(City, (0, 0), (50, 0), (50, 50));
            Add(City, (200, 0), (200, 50));
            string before = ToJson(_network);
            EditResult result = edit(_editor, _network);

            Assert.That(result.Success, Is.False);
            Assert.That(result.Error, Is.EqualTo(error));
            Assert.That(result.ChangedRoadIds, Is.Empty);
            Assert.That(ToJson(_network), Is.EqualTo(before));
        }

        [Test]
        public void RepeatedPoints_BecomeOne()
        {
            int road = Add(City, (0, 0), (50, 0), (50, 0), (50, 50), (50, 50));

            Assert.That(_network.FindRoad(road).Corners, Has.Count.EqualTo(1));
        }

        [Test]
        public void Clone_IsIndependent()
        {
            int road = Add(City, (0, 0), (50, 0), (50, 50));
            _network.FindRoad(road).Ranges.Add(new RoadRange { Start = 1, End = 2 });
            string before = ToJson(_network);

            RoadNetwork copy = _network.Clone();
            Assert.That(ToJson(copy), Is.EqualTo(before));
            copy.NextId = 99;
            copy.Nodes[0].Position.X = 7;
            copy.Roads[0].Corners[0].Radius = 7;
            copy.Roads[0].Ranges[0].Start = 7;
            copy.Roads.Clear();

            Assert.That(ToJson(_network), Is.EqualTo(before));
        }

        [Test]
        public void SavedNetwork_GivesTheSameMesh()
        {
            int road = Add(City, (0, 0), (120.1, 0), (150, 110));
            _network.FindRoad(road).Ranges.Add(new RoadRange { Kind = RangeKind.NoSidewalk, Start = 20, End = 30 });
            RoadNetwork loaded = JsonSerializer.Deserialize<RoadNetwork>(ToJson(_network), Json);

            Assert.That(ToJson(loaded), Is.EqualTo(ToJson(_network)));
            Assert.That(MeshAssert.Values(Mesh(loaded)), Is.EqualTo(MeshAssert.Values(Mesh(_network))));

            RoadMesh Mesh(RoadNetwork network)
            {
                Road saved = network.FindRoad(road);
                return RoadMeshBuilder.Build(
                    RoadShapeBuilder.Build(network, saved, _types), _types.Find(City), saved.Ranges,
                    MeshQuality.Realistic);
            }
        }

        [Test]
        public void BrokenRoad_DoesNotStopOtherEdits()
        {
            _network.Roads.Add(new Road { Id = 1, StartNodeId = 50, EndNodeId = 51, TypeId = City });
            _network.NextId = 2;

            Assert.That(RoadShapeBuilder.Build(_network, _network.Roads[0], _types), Is.Null);
            Assert.That(_editor.AddRoad(City, Points((0, 0), (50, 0))).Success);
            Assert.That(_editor.RemoveRoad(1).Success);
        }

        private static readonly JsonSerializerOptions Json = new JsonSerializerOptions { IncludeFields = true };

        private static string ToJson(RoadNetwork network) => JsonSerializer.Serialize(network, Json);

        [Test]
        public void AddRange_KeepsItsOwnCopyInsideTheRoad()
        {
            int road = Add(City, (0, 0), (100, 0));
            int other = Add(City, (0, 50), (100, 50));
            var range = new RoadRange { Start = 20, End = 40, Kind = RangeKind.NoKerb };

            EditResult result = _editor.AddRange(road, range);
            _editor.AddRange(road, new RoadRange { Start = -5, End = 130, Kind = RangeKind.NoSidewalk });
            range.End = 99;

            Assert.That(result.RoadId, Is.EqualTo(road));
            Assert.That(result.ChangedRoadIds, Is.EqualTo(new[] { road }));
            List<RoadRange> ranges = _network.FindRoad(road).Ranges;
            Assert.That(ranges.Select(item => item.Kind), Is.EqualTo(new[] { RangeKind.NoKerb, RangeKind.NoSidewalk }));
            AssertRange(ranges[0], 20, 40);
            AssertRange(ranges[1], 0, 100);
            Assert.That(_network.FindRoad(other).Ranges, Is.Empty);
        }

        [TestCase(double.NaN, 40, EditError.NotFinite)]
        [TestCase(20, double.PositiveInfinity, EditError.NotFinite)]
        [TestCase(40, 40, EditError.TooShort)]
        [TestCase(40, 20, EditError.TooShort)]
        [TestCase(120, 130, EditError.TooShort)]
        public void BadRange_ChangesNothing(double start, double end, EditError error)
        {
            int road = Add(City, (0, 0), (100, 0));
            _editor.AddRange(road, new RoadRange { Start = 20, End = 40 });
            var bad = new RoadRange { Start = start, End = end };

            Assert.That(_editor.AddRange(road, bad).Error, Is.EqualTo(error));
            Assert.That(_editor.ChangeRange(road, 0, bad).Error, Is.EqualTo(error));
            AssertRange(_network.FindRoad(road).Ranges.Single(), 20, 40);
        }

        [Test]
        public void ChangingAndRemovingARange_LeaveTheOthersAlone()
        {
            int road = Add(City, (0, 0), (100, 0));
            for (int i = 0; i < 3; i++)
            {
                _editor.AddRange(road, new RoadRange { Start = i * 10, End = i * 10 + 5 });
            }

            _editor.ChangeRange(road, 1, new RoadRange { Start = 50, End = 60, Side = RoadSide.Left });
            List<RoadRange> ranges = _network.FindRoad(road).Ranges;
            Assert.That(ranges.Select(range => range.Start), Is.EqualTo(new[] { 0, 50, 20 }));
            Assert.That(ranges[1].Side, Is.EqualTo(RoadSide.Left));

            _editor.RemoveRange(road, 1);
            Assert.That(ranges.Select(range => range.Start), Is.EqualTo(new[] { 0, 20 }));
        }

        [Test]
        public void ObjectRange_NeedsTheNewestVersion()
        {
            int road = Add(City, (0, 0), (100, 0));
            _editor.AddRange(road, new RoadRange { Start = 20, End = 40, Kind = RangeKind.NoKerb });
            Assert.That(_network.Version, Is.EqualTo(1));

            var trees = new RoadRange { Start = 20, End = 40, Side = RoadSide.Left, Kind = RangeKind.Objects };
            _editor.AddRange(road, trees);
            Assert.That(_network.Version, Is.EqualTo(3));

            _editor.Reverse(road);
            RoadRange range = _network.FindRoad(road).Ranges[1];
            AssertRange(range, 60, 80);
            Assert.That((range.Side, range.Kind), Is.EqualTo((RoadSide.Right, RangeKind.Objects)));
        }

        [Test]
        public void MissingRange_IsNotFound()
        {
            int road = Add(City, (0, 0), (100, 0));
            var range = new RoadRange { Start = 20, End = 40 };

            Assert.That(_editor.AddRange(99, range).Error, Is.EqualTo(EditError.NotFound));
            Assert.That(_editor.ChangeRange(road, 0, range).Error, Is.EqualTo(EditError.NotFound));
            Assert.That(_editor.RemoveRange(road, 0).Error, Is.EqualTo(EditError.NotFound));
            Assert.That(_editor.RemoveRange(road, -1).Error, Is.EqualTo(EditError.NotFound));
        }

        private static Vec3[] Points(params (double X, double Z)[] points) =>
            points.Select(p => new Vec3(p.X, 0, p.Z)).ToArray();

        private void Use(RoadNetwork network)
        {
            _network = network;
            _editor = new RoadNetworkEditor(network, _types);
        }

        private int Add(string type, params (double X, double Z)[] points)
        {
            EditResult result = _editor.AddRoad(type, Points(points));
            Assert.That(result.Success, result.Error.ToString());
            return result.RoadId;
        }

        private RoadNode Start(int road) => _network.FindNode(_network.FindRoad(road).StartNodeId);

        private RoadNode End(int road) => _network.FindNode(_network.FindRoad(road).EndNodeId);

        private RoadPointId[] PointsOf(int road)
        {
            Road found = _network.FindRoad(road);
            return found.Corners.Select((_, index) => RoadPointId.Corner(road, index))
                .Append(RoadPointId.Node(found.StartNodeId)).Append(RoadPointId.Node(found.EndNodeId)).ToArray();
        }

        private RoadShape Shape(int road) => RoadShapeBuilder.Build(_network, _network.FindRoad(road), _types);

        private static void AssertRange(RoadRange range, double start, double end)
        {
            Assert.That(range.Start, Is.EqualTo(start).Within(1e-6));
            Assert.That(range.End, Is.EqualTo(end).Within(1e-6));
        }

        private void AssertAttached(RoadNode node)
        {
            RoadShape host = Shape(node.OnRoadId);
            Assert.That(host.Plan.Nearest(node.Position.Plan).Gap, Is.LessThan(1e-6));
            Vec3 expected = host.PointAt(node.OnRoadDistance).Position;
            Assert.That((expected - node.Position).Length, Is.LessThan(1e-6));
        }
    }
}
