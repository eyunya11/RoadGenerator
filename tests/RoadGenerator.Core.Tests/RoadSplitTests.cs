using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace RoadGenerator.Core.Tests
{
    public class RoadSplitTests : NetworkFixture
    {
        [TestCase(30)]
        [TestCase(80)]
        [TestCase(100)]
        [TestCase(150)]
        public void Split_KeepsTheShape(double distance)
        {
            // カーブは 80 m から始まり、100 m は円弧の途中。
            int road = Editor.AddRoad(
                City, new Vec3(0, 0, 0), new[] { Fixed(120, 3, 0, 40) }, new Vec3(120, 0, 120)).RoadId;
            Assert.That(Shape(road).Plan.Corners[0].StartDistance, Is.EqualTo(80).Within(1e-9));

            (double plan, double height) = SplitAndCompare(road, distance);
            Assert.That(plan, Is.LessThan(0.01));
            Assert.That(height, Is.LessThan(0.01));
        }

        [TestCase(95)]
        [TestCase(100)]
        [TestCase(112)]
        public void SplitInsideAVerticalCurve_KeepsTheHeight(double distance)
        {
            int road = Add(City, (0, 0, 0), (200, 0, 0));
            SetHeights(road, (100, 4));
            Assert.That(SplitAndCompare(road, distance).Height, Is.LessThan(0.01));
        }

        [Test]
        public void RandomRoads_KeepTheShape()
        {
            var random = new Random(1);
            int tested = 0;
            int off = 0;
            for (int i = 0; i < 500; i++)
            {
                Use(new RoadNetwork());
                int road = AddRandom(random);
                double length = Shape(road).Length;
                (double plan, double height) = SplitAndCompare(road, 1 + random.NextDouble() * (length - 2));
                Assert.That(Math.Max(plan, height), Is.LessThan(0.2), $"{i} 本目");
                tested++;
                off += Math.Max(plan, height) > 0.01 ? 1 : 0;
            }

            Assert.That(tested, Is.EqualTo(500));
            Assert.That(off, Is.LessThanOrEqualTo(5));
        }

        [Test]
        public void SqueezedFreeCorner_KeepsTheShape()
        {
            var free = new RoadCorner
            {
                Position = new Vec3(60, 0, 0), Mode = CornerMode.Free,
                StartLength = 50, StartHandle = 20, EndHandle = 20, EndLength = 50,
            };
            int road = Editor.AddRoad(
                City, new Vec3(0, 0, 0), new[] { free, Fixed(60, 0, 60, 40) }, new Vec3(140, 0, 60)).RoadId;
            double start = Shape(road).Plan.Corners[1].StartDistance;

            Assert.That(SplitAndCompare(road, start + 5).Plan, Is.LessThan(0.01));
        }

        [TestCase(0.4)]
        [TestCase(99.6)]
        public void SplitAtTheEnd_IsRefused(double distance)
        {
            int road = Add(City, (0, 0, 0), (100, 0, 0));
            AssertRefused(EditError.TooShort, () => Editor.Split(road, distance));
        }

        [Test]
        public void BadSplits_ChangeNothing()
        {
            int road = Add(City, (0, 0, 0), (100, 0, 0), (100, 0, 100));
            RoadEditing.BeginFree(Editor, RoadPointId.Corner(road, 0));
            AssertRefused(EditError.NotFound, () => Editor.Split(road, Shape(road).Length / 2));
            AssertRefused(EditError.NotFound, () => Editor.Split(99, 10));
            AssertRefused(EditError.NotFinite, () => Editor.Split(road, double.NaN));
        }

        [TestCase(50, true, 30)]
        [TestCase(10, false, 20)]
        public void Branch_StaysOnItsPart(double distance, bool isOnFirst, double expected)
        {
            int road = Add(City, (0, 0, 0), (100, 0, 0));
            int branch = Add(Rural, (30, 0, 0), (30, 0, 60));
            int second = Editor.Split(road, distance).RoadId;

            RoadNode node = Start(branch);
            AssertNear(node.Position, new Vec3(30, 0, 0));
            Assert.That(node.OnRoadId, Is.EqualTo(isOnFirst ? road : second));
            Assert.That(node.OnRoadDistance, Is.EqualTo(expected).Within(1e-6));
        }

        [Test]
        public void SplitAtABranch_SharesTheEnd()
        {
            int road = Add(City, (0, 0, 0), (100, 0, 0));
            int branch = Add(Rural, (30, 0, 0), (30, 0, 60));
            EditResult result = Editor.Split(road, 30.005);

            Assert.That(End(road), Is.SameAs(Start(result.RoadId)));
            Assert.That(Start(branch), Is.SameAs(End(road)));
            Assert.That(End(road).OnRoadId, Is.Zero);
            Assert.That(Network.Nodes, Has.Count.EqualTo(4));
            Assert.That(result.ChangedRoadIds, Is.EqualTo(new[] { road, branch, result.RoadId }));
        }

        [TestCase(20)]
        [TestCase(150)]
        public void SelfAttachedEnd_StaysAttached(double distance)
        {
            int road = Add(City, (0, 0, 0), (100, 0, 0), (100, 0, 60), (50, 0, 60), (50, 0, 0));
            Vec3 end = End(road).Position;
            Assert.That(End(road).OnRoadId, Is.EqualTo(road));

            int second = Editor.Split(road, distance).RoadId;
            AssertNear(End(second).Position, end);
            Assert.That(End(second).OnRoadId, Is.EqualTo(distance < 50 ? second : road));
            AssertAttached(End(second));
        }

        [Test]
        public void Loop_CanBeSplit()
        {
            int road = Add(City, (0, 0, 0), (100, 0, 0), (100, 0, 100), (0, 0, 100), (0, 0, 0));
            Assert.That(Start(road), Is.SameAs(End(road)));
            int second = Editor.Split(road, 150).RoadId;

            Assert.That(End(second), Is.SameAs(Start(road)));
            Assert.That(End(road), Is.SameAs(Start(second)));
        }

        [Test]
        public void CutRange_ReachesTheNewEnd()
        {
            // 少しでも短いと、継ぎ目の手前で縁石が立ち上がる。
            var random = new Random(4);
            for (int i = 0; i < 300; i++)
            {
                Use(new RoadNetwork());
                int road = AddRandom(random);
                double length = Shape(road).Length;
                Road(road).Ranges.Add(new RoadRange { Kind = RangeKind.NoKerb, Start = 0, End = length });
                int second = Editor.Split(road, 1 + random.NextDouble() * (length - 2)).RoadId;

                Assert.That(Road(road).Ranges.Single().End, Is.EqualTo(Shape(road).Length), $"{i} 本目の前半");
                Assert.That(Road(second).Ranges.Single().Start, Is.EqualTo(0));
                Assert.That(Road(second).Ranges.Single().End, Is.EqualTo(Shape(second).Length), $"{i} 本目の後半");
            }
        }

        [Test]
        public void Ranges_AreCut()
        {
            int road = Add(City, (0, 0, 0), (100, 0, 0));
            Road(road).Ranges.Add(new RoadRange { Start = 20, End = 60, Kind = RangeKind.NoKerb });
            Road(road).Ranges.Add(new RoadRange { Start = 70, End = 80, Kind = RangeKind.NoSidewalk });
            Road(road).HasCollider = false;
            Road second = Road(Editor.Split(road, 50).RoadId);

            RoadRange first = Road(road).Ranges.Single();
            Assert.That((first.Start, first.End), Is.EqualTo((20.0, 50.0)));
            Assert.That(second.Ranges.Select(r => (r.Start, r.End, r.Kind)), Is.EqualTo(new[]
            {
                (0.0, 10.0, RangeKind.NoKerb), (20.0, 30.0, RangeKind.NoSidewalk),
            }));
            Assert.That(second.HasCollider, Is.False);
            Assert.That(second.TypeId, Is.EqualTo(City));
        }

        [Test]
        public void SplitRoads_StayTwo()
        {
            int road = Add(City, (0, 0, 0), (100, 0, 0));
            Editor.Split(road, 50);
            RoadNode joint = End(road);
            Editor.MovePoints(new[] { RoadPointId.Node(joint.Id) }, new Vec3(0, 0, 20));
            Editor.JoinEnd(joint.Id);
            Assert.That(Network.Roads, Has.Count.EqualTo(2));
        }

        [TestCase(30, 1)]
        [TestCase(100, 2)]
        [TestCase(150, 1)]
        public void SplitAndJoin_GivesTheOldShape(double distance, int corners)
        {
            int road = Add(City, (0, 0, 0), (120, 3, 0), (120, 0, 120));
            RoadEditing.SetRadius(Editor, new[] { RoadPointId.Corner(road, 0) }, 40);
            RoadShape before = Shape(road);
            int second = Editor.Split(road, distance).RoadId;
            Assert.That(Editor.CanJoin(End(road).Id), Is.True);

            EditResult result = Editor.Join(End(road).Id);
            Assert.That(result.RoadId, Is.EqualTo(road));
            Assert.That(result.ChangedRoadIds, Is.EqualTo(new[] { road, second }));
            Assert.That(Road(road).Corners, Has.Count.EqualTo(corners));
            (double plan, double height) = Compare(before, s => Shape(road).PointAt(s).Position);
            Assert.That(plan, Is.LessThan(0.01));

            // 坂の丸みの途中で分けると、つないでも折れ点は2つのままなので、丸め方が少し変わる。
            Assert.That(height, Is.LessThan(corners == 2 ? 0.1 : 0.01));
        }

        [Test]
        public void SplitAndJoinOnASlope_GivesTheOldShape()
        {
            int road = Add(City, (0, 0, 0), (200, 0, 0));
            SetHeights(road, (100, 4));
            RoadShape before = Shape(road);
            Editor.Split(road, 95);
            Editor.Join(End(road).Id);

            Assert.That(Road(road).Corners, Is.Empty);
            Assert.That(Compare(before, s => Shape(road).PointAt(s).Position).Height, Is.LessThan(0.05));
        }

        [Test]
        public void Join_KeepsABendAndAHill()
        {
            int road = Add(City, (0, 0, 0), (100, 0, 0));
            Editor.Split(road, 50);
            Editor.MovePoints(new[] { RoadPointId.Node(End(road).Id) }, new Vec3(0, 2, 0));
            Editor.Join(End(road).Id);
            AssertNear(Road(road).Corners.Single().Position, new Vec3(50, 2, 0));
        }

        [Test]
        public void Join_WorksAgainstTheDirection()
        {
            int road = Add(City, (0, 0, 0), (50, 0, 0));
            int rural = Add(Rural, (50, 0, 0), (120, 0, 0));
            Add(City, (120, 0, 0), (50, 0, 0));
            Editor.RemoveRoad(rural);

            Assert.That(Network.Roads, Has.Count.EqualTo(2));
            Assert.That(Editor.Join(End(road).Id).Success, Is.True);
            Assert.That(Shape(road).Length, Is.EqualTo(120).Within(1e-6));
            Assert.That(Road(road).Corners, Is.Empty);
        }

        [Test]
        public void Join_IsRefusedWhereRoadsCannotBeOne()
        {
            int road = Add(City, (0, 0, 0), (100, 0, 0));
            Refuse(End(road).Id);
            Refuse(99);

            int rural = Add(Rural, (100, 0, 0), (200, 0, 0));
            Refuse(End(road).Id);
            Editor.SetType(rural, City);
            Assert.That(Editor.CanJoin(End(road).Id), Is.True);

            Road(rural).HasCollider = false;
            Refuse(End(road).Id);
            Road(rural).HasCollider = true;

            Editor.MovePoints(new[] { RoadPointId.Node(End(rural).Id) }, new Vec3(-199, 0, 1));
            Refuse(End(road).Id);

            Add(Rural, (100, 0, 0), (100, 0, 80));
            Refuse(End(road).Id);
        }

        private void Refuse(int nodeId)
        {
            Assert.That(Editor.CanJoin(nodeId), Is.False);
            AssertRefused(EditError.NotFound, () => Editor.Join(nodeId));
        }

        private static RoadCorner Fixed(double x, double y, double z, double radius) =>
            new RoadCorner { Position = new Vec3(x, y, z), Mode = CornerMode.Fixed, Radius = radius };

        /// <summary>角0〜5、勾配 ±6 % の道路。</summary>
        private int AddRandom(Random random)
        {
            var points = new List<Vec3> { new Vec3(0, 0, 0) };
            double direction = 0;
            int count = random.Next(2, 8);
            for (int i = 1; i < count; i++)
            {
                direction += (random.NextDouble() - 0.5) * 3;
                double length = 20 + random.NextDouble() * 100;
                points.Add(points[i - 1] + new Vec3(
                    length * Math.Cos(direction), (random.NextDouble() - 0.5) * 0.12 * length,
                    length * Math.Sin(direction)));
            }

            RoadCorner[] corners = points.Skip(1).Take(points.Count - 2).Select(point => random.Next(3) == 0
                ? Fixed(point.X, point.Y, point.Z, 8 + random.NextDouble() * 40)
                : new RoadCorner { Position = point }).ToArray();
            return Editor.AddRoad(City, points[0], corners, points[points.Count - 1]).RoadId;
        }

        private (double Plan, double Height) SplitAndCompare(int road, double distance)
        {
            RoadShape before = Shape(road);
            EditResult result = Editor.Split(road, distance);
            Assert.That(result.Success, result.Error.ToString());
            RoadShape first = Shape(road);
            RoadShape second = Shape(result.RoadId);
            return Compare(before, s => (s <= distance ? first.PointAt(s) : second.PointAt(s - distance)).Position);
        }

        private static (double Plan, double Height) Compare(RoadShape before, Func<double, Vec3> after)
        {
            double plan = 0;
            double height = 0;
            for (double s = 0; s <= before.Length; s += 1)
            {
                Vec3 gap = after(s) - before.PointAt(s).Position;
                plan = Math.Max(plan, gap.Plan.Length);
                height = Math.Max(height, Math.Abs(gap.Y));
            }

            return (plan, height);
        }
    }
}
