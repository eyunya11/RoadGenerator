using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace RoadGenerator.Core.Tests
{
    public class RoadCrossingTests : NetworkFixture
    {
        [Test]
        public void DrawnAcross_AddsOneJunction()
        {
            (int first, int second) = AddCross();
            RoadCrossing crossing = Network.Crossings.Single();

            Assert.That(new[] { crossing.FirstRoadId, crossing.SecondRoadId }, Is.EquivalentTo(new[] { first, second }));
            Assert.That(crossing.IsJunction);
            Assert.That(crossing.Id, Is.LessThan(Network.NextId));
            Assert.That(Editor.ChangedRoadIds, Is.EqualTo(new[] { first, second }));
            Assert.That(Network.Version, Is.EqualTo(4));
            AssertOnBothRoads(crossing);
        }

        [Test]
        public void DrawnAcrossThree_AddsThree()
        {
            foreach (double z in new[] { 0, 50, 100 })
            {
                Add(City, (-50, 0, z), (50, 0, z));
            }

            Add(City, (0, 0, -50), (0, 0, 150));
            Assert.That(Network.Crossings, Has.Count.EqualTo(3));
            Assert.That(Network.Crossings.Select(crossing => crossing.Id), Is.Unique);
        }

        [Test]
        public void SideRoad_AddsNone()
        {
            Add(City, (0, 0, 0), (100, 0, 0));
            Add(Rural, (50, 0, 0), (50, 0, 80));
            Assert.That(Network.Crossings, Is.Empty);
            Assert.That(Network.Version, Is.EqualTo(1));
        }

        [TestCase(0.99, CrossingKind.Junction)]
        [TestCase(1, CrossingKind.Separate)]
        [TestCase(-1.5, CrossingKind.Separate)]
        public void Height_DecidesTheKind(double height, CrossingKind kind)
        {
            Add(City, (0, 0, -50), (0, 0, 50));
            Add(City, (-50, height, 0), (50, height, 0));
            Assert.That(Network.Crossings.Single().Kind, Is.EqualTo(kind));
        }

        [Test]
        public void LiftedAndLowered_KeepsItsNumber()
        {
            (int _, int second) = AddCross();
            int id = Network.Crossings.Single().Id;
            Lift(second, 1.5);
            Assert.That(Network.Crossings.Single().Kind, Is.EqualTo(CrossingKind.Separate));
            Lift(second, -1.5);

            Assert.That(Network.Crossings.Single().Id, Is.EqualTo(id));
            Assert.That(Network.Crossings.Single().Kind, Is.EqualTo(CrossingKind.Junction));
        }

        [TestCase(14, CrossingKind.TooSharp)]
        [TestCase(16, CrossingKind.Junction)]
        [TestCase(166, CrossingKind.TooSharp)]
        public void Angle_DecidesTheKind(double degrees, CrossingKind kind)
        {
            double angle = degrees * Math.PI / 180;
            (double x, double z) = (Math.Sin(angle) * 80, Math.Cos(angle) * 80);
            Add(City, (0, 0, -80), (0, 0, 80));
            Add(City, (-x, 0, -z), (x, 0, z));
            Assert.That(Network.Crossings.Single().Kind, Is.EqualTo(kind));
        }

        [Test]
        public void MovedRoad_TakesItsCrossing()
        {
            (int first, int second) = AddCross();
            int id = Network.Crossings.Single().Id;
            Move(second, new Vec3(0, 0, 20));
            RoadCrossing crossing = Network.Crossings.Single();

            Assert.That(crossing.Id, Is.EqualTo(id));
            AssertNear(crossing.Position, new Vec3(0, 0, 20), 1e-3);
            AssertOnBothRoads(crossing);
            Assert.That(Editor.ChangedRoadIds, Does.Contain(first));

            Move(second, new Vec3(0, 0, 100));
            Assert.That(Network.Crossings, Is.Empty);
        }

        [Test]
        public void OneOfTwoMeetingsLost_KeepsTheNearer()
        {
            int line = Add(City, (-100, 0, 0), (100, 0, 0));
            int bent = Add(City, (-50, 0, -50), (-50, 0, 60), (50, 0, 60), (50, 0, -50));
            Assert.That(Network.Crossings, Has.Count.EqualTo(2));
            int right = Network.Crossings.Single(crossing => crossing.Position.X > 0).Id;
            Editor.MoveNode(Road(line).StartNodeId, new Vec3(0, 0, 0));

            Assert.That(Network.Crossings.Single().Id, Is.EqualTo(right));
            Assert.That(Network.FindRoad(bent), Is.Not.Null);
        }

        [Test]
        public void EarlierOverlap_StaysAnOverlap()
        {
            (int first, int second) = AddCross();
            ForgetCrossings();
            Move(second, new Vec3(0, 0, 1));
            Assert.That(Network.Crossings, Is.Empty);

            int third = Add(City, (-50, 0, 30), (50, 0, 30));
            RoadCrossing added = Network.Crossings.Single();
            Assert.That(new[] { added.FirstRoadId, added.SecondRoadId }, Is.EquivalentTo(new[] { first, third }));

            Assert.That(Overlaps(first, second, third), Has.Count.EqualTo(1));
            Assert.That(Overlaps(third), Is.Empty);
            EditResult result = Editor.AddCrossings(new[] { second });
            Assert.That(result.ChangedRoadIds, Is.EqualTo(new[] { first, second }));
            Assert.That(Network.Crossings, Has.Count.EqualTo(2));
            Assert.That(Overlaps(first, second, third), Is.Empty);
            AssertRefused(EditError.NotFound, () => Editor.AddCrossings(new[] { second }));
        }

        [Test]
        public void OneOverlap_BecomesACrossing()
        {
            int line = Add(City, (-100, 0, 0), (100, 0, 0));
            Add(City, (-50, 0, -50), (-50, 0, 60), (50, 0, 60), (50, 0, -50));
            ForgetCrossings();
            RoadOverlap right = Overlaps(line).Single(overlap => overlap.Meeting.Position.X > 0);

            Assert.That(Editor.AddCrossing(right).Success);
            AssertNear(Network.Crossings.Single().Position, new Vec3(50, 0, 0), 1e-3);
            AssertRefused(EditError.NotFound, () => Editor.AddCrossing(right));
        }

        [Test]
        public void Index_RemembersTheOverlapsThatCanBeJunctions()
        {
            int line = Add(City, (-100, 0, 0), (100, 0, 0));
            int[] roads = new[] { (0.0, 0), (30, 0), (60, 3) }
                .Select(item => Add(City, (item.Item1, item.Item2, -50), (item.Item1, item.Item2, 50))).ToArray();
            ForgetCrossings();
            var index = new RoadIndex(Network, Types);
            Assert.That(index.Overlaps.Select(overlap => overlap.SecondRoadId), Is.EqualTo(new[] { roads[0], roads[1] }));
            RoadOverlap kept = index.Overlaps[1];

            Editor.AddCrossing(index.Overlaps[0]);
            index.Refresh(new[] { roads[0] });
            Assert.That(index.Overlaps, Is.EqualTo(new[] { kept }));

            Editor.RemoveRoad(line);
            index.Refresh(new[] { line });
            Assert.That(index.Overlaps, Is.Empty);
        }

        [Test]
        public void EarlierOverlap_StaysAfterSplit()
        {
            (int first, int second) = AddCross();
            ForgetCrossings();
            Editor.Split(first, 40);
            Assert.That(Network.Crossings, Is.Empty);
            Assert.That(Overlaps(second), Has.Count.EqualTo(1));
        }

        [Test]
        public void EarlierOverlap_StaysAfterPassingAJoint()
        {
            int first = Add(City, (-100, 0, 0), (0, 0, 0));
            int next = Add(Rural, (0, 0, 0), (100, 0, 0));
            int across = Add(City, (-0.7, 0, -50), (-0.7, 0, 50));
            ForgetCrossings();
            Move(across, new Vec3(1.5, 0, 0));

            Assert.That(Overlaps(across).Single().FirstRoadId, Is.EqualTo(next));
            Assert.That(Network.Crossings, Is.Empty);
            Move(across, new Vec3(-1.5, 0, 0));
            Assert.That(Overlaps(across).Single().FirstRoadId, Is.EqualTo(first));
            Assert.That(Network.Crossings, Is.Empty);
        }

        [Test]
        public void EarlierOverlap_StaysAfterJoiningAtACorner()
        {
            int first = Add(City, (0, 0, 100), (0, 0, 0));
            int second = Add(Rural, (0, 0, 0), (100, 0, 0));
            int across = Add(City, (80, 0, -30), (80, 0, 40));
            Road(second).TypeId = City;
            ForgetCrossings();
            EditResult result = Editor.Join(End(first).Id);

            Assert.That(result.Success, result.Error.ToString());
            Assert.That(Overlaps(across), Has.Count.EqualTo(1));
            Assert.That(Network.Crossings, Is.Empty);
        }

        [Test]
        public void Split_MovesTheCrossingToTheNewRoad()
        {
            (int first, int second) = AddCross();
            int id = Network.Crossings.Single().Id;
            int half = Editor.Split(first, 40).RoadId;
            RoadCrossing crossing = Network.Crossings.Single();

            Assert.That(crossing.Id, Is.EqualTo(id));
            Assert.That(new[] { crossing.FirstRoadId, crossing.SecondRoadId }, Is.EquivalentTo(new[] { half, second }));
            AssertOnBothRoads(crossing);

            Editor.Join(Road(first).EndNodeId);
            Assert.That(Network.Crossings.Single().Id, Is.EqualTo(id));
            AssertOnBothRoads(Network.Crossings.Single());
        }

        [TestCase(50)]
        [TestCase(50.3)]
        public void SplitOnTheCrossing_AttachesTheEnds_AndJoinBringsItBack(double distance)
        {
            (int first, int second) = AddCross();
            int half = Editor.Split(first, distance).RoadId;
            RoadNode joint = End(first);

            Assert.That(Network.Crossings, Is.Empty);
            Assert.That(joint.OnRoadId, Is.EqualTo(second));
            Assert.That(Road(half).StartNodeId, Is.EqualTo(joint.Id));
            AssertAttached(joint);

            Assert.That(Editor.CanJoin(joint.Id));
            Editor.Join(joint.Id);
            RoadCrossing crossing = Network.Crossings.Single();
            Assert.That(crossing.IsJunction);
            AssertOnBothRoads(crossing);
        }

        [Test]
        public void Reverse_KeepsThePlace()
        {
            int first = Add(City, (0, 0, -30), (0, 0, 70));
            Add(City, (-50, 0, 0), (50, 0, 0));
            int id = Network.Crossings.Single().Id;
            Editor.Reverse(first);
            RoadCrossing crossing = Network.Crossings.Single();

            Assert.That(crossing.Id, Is.EqualTo(id));
            Assert.That(DistanceOn(crossing, first), Is.EqualTo(70).Within(1e-3));
        }

        [Test]
        public void IgnoredMark_StaysAfterMoving()
        {
            (int first, int second) = AddCross();
            int id = Network.Crossings.Single().Id;
            Assert.That(Editor.SetCrossingIgnored(id, true).ChangedRoadIds, Is.EqualTo(new[] { first, second }));
            Move(second, new Vec3(0, 0, 5));
            Assert.That(Network.Crossings.Single().IsIgnored);

            Editor.SetCrossingIgnored(id, false);
            Assert.That(Network.Crossings.Single().IsJunction);
            AssertRefused(EditError.NotFound, () => Editor.SetCrossingIgnored(999, true));
        }

        [Test]
        public void RemovedRoad_ReportsTheOtherRoad()
        {
            (int first, int second) = AddCross();
            Assert.That(Editor.RemoveRoad(second).ChangedRoadIds, Is.EqualTo(new[] { first, second }));
            Assert.That(Network.Crossings, Is.Empty);
        }

        [Test]
        public void ParallelCopy_MakesItsOwnCrossing()
        {
            (int first, int _) = AddCross();
            var selection = new RoadSelection();
            selection.SelectRoad(Network, first);
            RoadPath.TryFind(new RoadIndex(Network, Types), selection, out RoadPath path);
            RoadTidying.CopyParallel(Editor, path, new CopyPlan { Gap = 20 });

            Assert.That(Network.Crossings, Has.Count.EqualTo(2));
        }

        [Test]
        public void Loop_CrossesItself()
        {
            int loop = Add(City, (-60, 0, 0), (100, 0, 0), (100, 0, 100), (0, 0, 100), (0, 0, -60));
            RoadCrossing crossing = Network.Crossings.Single();

            Assert.That(crossing.FirstRoadId, Is.EqualTo(loop));
            Assert.That(crossing.SecondRoadId, Is.EqualTo(loop));
            Assert.That(crossing.FirstDistance, Is.LessThan(crossing.SecondDistance));
        }

        [Test]
        public void CrossingWithoutItsRoad_IsKept()
        {
            (int first, int _) = AddCross();
            Network.Crossings.Add(new RoadCrossing { Id = 500, FirstRoadId = first, SecondRoadId = 999 });
            Move(first, new Vec3(1, 0, 0));
            Assert.That(Network.FindCrossing(500), Is.Not.Null);
        }

        private (int First, int Second) AddCross() =>
            (Add(City, (0, 0, -50), (0, 0, 50)), Add(City, (-50, 0, 0), (50, 0, 0)));

        /// <summary>交わりを記録しない、前の版のデータにする。</summary>
        private void ForgetCrossings()
        {
            Network.Crossings.Clear();
            Use(Network);
        }

        private void Move(int road, Vec3 offset)
        {
            var selection = new RoadSelection();
            selection.SelectRoad(Network, road);
            EditResult result = Editor.MovePoints(selection.AllPoints(Network), offset);
            Assert.That(result.Success, result.Error.ToString());
        }

        private void Lift(int road, double height) => Move(road, new Vec3(0, height, 0));

        private IReadOnlyList<RoadOverlap> Overlaps(params int[] roads) =>
            OverlapFinder.Find(new RoadIndex(Network, Types), roads);

        private static double DistanceOn(RoadCrossing crossing, int road) =>
            crossing.FirstRoadId == road ? crossing.FirstDistance : crossing.SecondDistance;

        private void AssertOnBothRoads(RoadCrossing crossing)
        {
            Assert.That((Shape(crossing.FirstRoadId).Plan.PointAt(crossing.FirstDistance).Position - crossing.Position.Plan).Length, Is.LessThan(1e-3));
            Assert.That((Shape(crossing.SecondRoadId).Plan.PointAt(crossing.SecondDistance).Position - crossing.Position.Plan).Length, Is.LessThan(1e-3));
        }
    }
}
