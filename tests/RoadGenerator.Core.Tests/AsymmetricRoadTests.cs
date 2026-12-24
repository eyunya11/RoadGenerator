using System;
using System.Linq;
using NUnit.Framework;

namespace RoadGenerator.Core.Tests
{
    /// <summary>左にだけ歩道がある種類の道路。</summary>
    public class AsymmetricRoadTests : TidyingFixture
    {
        private const string OneSided = "one-sided";

        [OneTimeSetUp]
        public void CreateTypes()
        {
            RoadType type = StandardRoadTypes.All.Single(t => t.Id == City);
            type.Id = OneSided;
            type.Ground.Bands.RemoveAt(5);
            Types = new RoadTypeLibrary(StandardRoadTypes.All.Append(type).ToArray());
        }

        [Test]
        public void DrawingFromTheStart_ContinuesTheSidewalk()
        {
            int first = Add(OneSided, (0, 0, 0), (100, 0, 0));
            Add(OneSided, (0, 0, 0), (-50, 0, 0));

            Assert.That(Network.Roads.Single().Id, Is.EqualTo(first));
            Assert.That(SidewalkSide(first, 10), Is.EqualTo(1));
            Assert.That(SidewalkSide(first, 140), Is.EqualTo(1));
        }

        [TestCase(OneSided, 2)]
        [TestCase(City, 1)]
        public void DrawingBetweenOppositeRoads_KeepsBothSidewalks(string type, int roads)
        {
            int first = Add(type, (0, 0, 0), (100, 0, 0));
            int second = Add(type, (300, 0, 0), (200, 0, 0));
            Add(type, (100, 0, 0), (200, 0, 0));

            Assert.That(Network.Roads, Has.Count.EqualTo(roads));
            if (roads == 2)
            {
                Assert.That(End(first).Id, Is.EqualTo(End(second).Id));
                Assert.That(End(first).Position.X, Is.EqualTo(200));
                Assert.That(SidewalkSide(first, 50), Is.EqualTo(1));
                Assert.That(SidewalkSide(second, 50), Is.EqualTo(-1));
            }
        }

        [TestCase(true, 2)]
        [TestCase(false, 1)]
        public void JoinEnd_MergesOnlyInTheSameDirection(bool isOpposite, int roads)
        {
            int first = Add(OneSided, (0, 0, 0), (100, 0, 0));
            int second = isOpposite
                ? Add(OneSided, (200, 0, 0), (110, 0, 0))
                : Add(OneSided, (110, 0, 0), (200, 0, 0));
            RoadNode moved = isOpposite ? End(second) : Start(second);
            Editor.MoveNode(moved.Id, new Vec3(100, 0, 0));
            Editor.JoinEnd(moved.Id);

            Assert.That(Network.Roads, Has.Count.EqualTo(roads));
            Assert.That(SidewalkSide(first, 50), Is.EqualTo(1));
            if (isOpposite)
            {
                Assert.That(End(second).Id, Is.EqualTo(End(first).Id));
                Assert.That(SidewalkSide(second, 50), Is.EqualTo(-1));
                Assert.That(Editor.CanJoin(End(first).Id), Is.False);
                AssertRefused(EditError.NotFound, () => Editor.Join(End(first).Id));
            }
        }

        [Test]
        public void Split_KeepsTheSideAndCanBeJoined()
        {
            int road = Add(OneSided, (0, 0, 0), (100, 0, 0));
            int second = Editor.Split(road, 40).RoadId;
            Assert.That(SidewalkSide(road, 20), Is.EqualTo(1));
            Assert.That(SidewalkSide(second, 20), Is.EqualTo(1));
            Assert.That(Editor.CanJoin(End(road).Id), Is.True);
        }

        [Test]
        public void Copy_KeepsTheSide()
        {
            int road = Add(OneSided, (0, 0, 0), (100, 0, 0));
            int copy = RoadTidying.CopyParallel(Editor, Whole(road), new CopyPlan { Gap = 20 }).RoadId;
            Assert.That(SidewalkSide(copy, 20), Is.EqualTo(1));
            Assert.That(SidewalkSide(road, 20), Is.EqualTo(1));
        }

        [Test]
        public void Copy_KeepsTheSidesOfOppositeRoads([Values] bool isReversed)
        {
            int first = Add(OneSided, (0, 0, 0), (100, 0, 0));
            int second = Add(OneSided, (200, 0, 0), (110, 0, 0));
            Editor.MoveNode(End(second).Id, new Vec3(100, 0, 0));
            Editor.JoinEnd(End(second).Id);
            Assert.That(Network.Roads, Has.Count.EqualTo(2));

            var plan = new CopyPlan { Gap = 30, IsReversed = isReversed };
            EditResult result = RoadTidying.CopyParallel(Editor, Whole(first, second), plan);

            Assert.That(result.Success, Is.True);
            Road[] copies = Network.Roads.Where(road => road.Id != first && road.Id != second).ToArray();
            Assert.That(copies, Has.Length.EqualTo(2));
            int sign = isReversed ? -1 : 1;
            foreach (Road copy in copies)
            {
                bool isFirstHalf = Shape(copy.Id).PointAt(Shape(copy.Id).Length / 2).Position.X < 100;
                Assert.That(SidewalkSide(copy.Id, 50), Is.EqualTo(isFirstHalf ? sign : -sign));
            }
        }

        /// <summary>角が3つ以上あると、直線を分け合う順で半径が変わりやすい。</summary>
        [Test]
        public void Reverse_KeepsTheLineOfWindingRoads()
        {
            var random = new Random(1);
            for (int i = 0; i < 300; i++)
            {
                CreateNetwork();
                var points = new (double, double, double)[random.Next(4, 11)];
                double x = 0;
                for (int j = 0; j < points.Length; j++)
                {
                    points[j] = (x, random.Next(0, 5), random.NextDouble() * 120);
                    x += 30 + random.NextDouble() * 80;
                }

                int road = Add(OneSided, points);
                RoadShape old = Shape(road);
                Editor.Reverse(road);
                AssertSameFromTheOtherEnd(old, Shape(road));
            }
        }

        [Test]
        public void Reverse_MovesOnlyTheSidewalk()
        {
            int road = Add(OneSided, (0, 0, 0), (80, 2, 0), (90, 1, 90), (200, 6, 100), (260, 0, 40));
            SetHeights(road, (30, 3), (190, 5));
            int before = Add(City, At(road, 60), (60, 0, -100));
            int after = Add(City, At(road, 240), (300, 0, 200));
            Road(road).Ranges.Add(new RoadRange { Kind = RangeKind.NoKerb, Side = RoadSide.Left, Start = 20, End = 40 });
            RoadShape old = Shape(road);
            Vec3[] ends = { Start(before).Position, Start(after).Position };

            EditResult result = Editor.Reverse(road);

            Assert.That(result.ChangedRoadIds, Does.Contain(road));
            AssertSameFromTheOtherEnd(old, Shape(road));
            AssertNear(Start(before).Position, ends[0]);
            AssertNear(Start(after).Position, ends[1]);
            AssertAttached(Start(before));
            AssertAttached(Start(after));
            RoadRange range = Road(road).Ranges.Single();
            Assert.That(range.Side, Is.EqualTo(RoadSide.Right));
            Assert.That(range.Start, Is.EqualTo(old.Length - 40).Within(1e-6));
            Assert.That(range.End, Is.EqualTo(old.Length - 20).Within(1e-6));

            // 進む向きが逆になり、左にだけある歩道は、見えている側が入れ替わる。
            Vec2 direction = Shape(road).Plan.PointAt(old.Length - 10).Direction;
            Assert.That((direction + old.Plan.PointAt(10).Direction).Length, Is.LessThan(1e-6));

            Editor.Reverse(road);
            RoadShape again = Shape(road);
            for (double d = 0; d < old.Length; d += 5)
            {
                AssertNear(again.PointAt(d).Position, old.PointAt(d).Position);
            }
        }

        [Test]
        public void Reverse_KeepsALoopAndItsOwnEnd()
        {
            int loop = Add(OneSided, (0, 0, 0), (80, 0, 0), (80, 0, 80), (0, 0, 80), (0, 0, 0));
            RoadShape old = Shape(loop);
            Editor.Reverse(loop);
            Assert.That(Road(loop).StartNodeId, Is.EqualTo(Road(loop).EndNodeId));
            AssertSameFromTheOtherEnd(old, Shape(loop));

            int lasso = Add(OneSided, (300, 0, 0), (400, 0, 0), (400, 0, 80), (340, 0, 80), (340, 0, 0));
            Assert.That(End(lasso).OnRoadId, Is.EqualTo(lasso));
            old = Shape(lasso);
            Editor.Reverse(lasso);
            Assert.That(Start(lasso).OnRoadId, Is.EqualTo(lasso));
            AssertAttached(Start(lasso));
            AssertSameFromTheOtherEnd(old, Shape(lasso));

            AssertRefused(EditError.NotFound, () => Editor.Reverse(999));
        }

        private static void AssertSameFromTheOtherEnd(RoadShape before, RoadShape after)
        {
            Assert.That(after.Length, Is.EqualTo(before.Length).Within(1e-6));
            for (double d = 0; d < before.Length; d += 5)
            {
                AssertNear(after.PointAt(before.Length - d).Position, before.PointAt(d).Position);
            }
        }

        private (double X, double Y, double Z) At(int road, double distance)
        {
            Vec3 position = Shape(road).PointAt(distance).Position;
            return (position.X, position.Y, position.Z);
        }

        /// <summary>X方向の道路で、左の歩道が +Z 側にあれば1、−Z 側にあれば−1。</summary>
        private double SidewalkSide(int road, double distance) =>
            Math.Round(Shape(road).Plan.PointAt(distance).Direction.X, 6);
    }
}
