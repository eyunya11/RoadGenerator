using System;
using System.Diagnostics;
using System.Linq;
using NUnit.Framework;

namespace RoadGenerator.Core.Tests
{
    public class RoadIndexTests
    {
        private const string City = "city-two-lane";

        // 街の2車線は、歩道2 + 路肩0.5 + 車線3 が左右にある。
        private const double HalfWidth = 5.5;

        private readonly RoadTypeLibrary _types = new RoadTypeLibrary(StandardRoadTypes.All);
        private RoadNetwork _network;

        [SetUp]
        public void SetUp() => _network = new RoadNetwork();

        [Test]
        public void StraightDown_FindsThePlaceOnTheRoad()
        {
            int road = Add(new Vec3(0, 0, 0), new Vec3(100, 0, 0));

            Assert.That(Index().TryPick(Down(30, 2), out RoadHit hit));
            Assert.That(hit.RoadId, Is.EqualTo(road));
            Assert.That(hit.Distance, Is.EqualTo(30).Within(1e-9));
            Assert.That((hit.Position - new Vec3(30, 0, 0)).Length, Is.LessThan(1e-9));
            Assert.That(hit.RayDistance, Is.EqualTo(50).Within(1e-9));
            Assert.That(Index().HalfWidth(road), Is.EqualTo(HalfWidth));
        }

        [TestCase(HalfWidth - 0.1, true)]
        [TestCase(HalfWidth + 0.1, false)]
        [TestCase(-HalfWidth - 0.1, false)]
        public void OnlyTheRoadWidth_IsHit(double z, bool isHit)
        {
            Add(new Vec3(0, 0, 0), new Vec3(100, 0, 0));
            Assert.That(Index().TryPick(Down(30, z), out _), Is.EqualTo(isHit));
        }

        [Test]
        public void NearerRoad_IsFoundFirst()
        {
            int low = Add(new Vec3(0, 0, 0), new Vec3(100, 0, 0));
            int high = Add(new Vec3(50, 6, -50), new Vec3(50, 6, 50));

            Index().TryPick(Down(50, 0), out RoadHit fromAbove);
            Index().TryPick(new Ray3(new Vec3(50, -50, 0), new Vec3(0, 1, 0)), out RoadHit fromBelow);
            Assert.That(fromAbove.RoadId, Is.EqualTo(high));
            Assert.That(fromBelow.RoadId, Is.EqualTo(low));
        }

        [Test]
        public void RoadBehindTheView_IsNotHit()
        {
            Add(new Vec3(0, 0, 0), new Vec3(100, 0, 0));
            Assert.That(Index().TryPick(new Ray3(new Vec3(30, 50, 0), new Vec3(0, 1, 0)), out _), Is.False);
        }

        [Test]
        public void SlantedView_HitsTheRaisedRoad()
        {
            Add(new Vec3(0, 6, 0), new Vec3(100, 6, 0));
            double angle = 20 * Math.PI / 180;
            var direction = new Vec3(Math.Cos(angle) * 0.6, -Math.Sin(angle), Math.Cos(angle) * 0.8);
            var origin = new Vec3(30 - direction.X * 80, 6 - direction.Y * 80, -direction.Z * 80);

            Assert.That(Index().TryPick(new Ray3(origin, direction), out RoadHit hit));
            Assert.That(hit.Distance, Is.EqualTo(30).Within(0.05));
            Assert.That(hit.RayDistance, Is.EqualTo(80).Within(0.05));
        }

        [Test]
        public void Curve_ReturnsAPlaceOnTheCenterLine()
        {
            int road = Add(new Vec3(0, 0, 0), new Vec3(15, 2, 0), new Vec3(15, 4, 15));
            RoadIndex index = Index();
            RoadShape shape = index.Shape(road);
            for (double distance = 0.5; distance < shape.Length; distance += 0.5)
            {
                Vec2 aim = shape.Plan.PointAt(distance).Offset(1);
                Assert.That(index.TryPick(Down(aim.X, aim.Z), out RoadHit hit), $"{distance}");
                Assert.That(hit.Distance, Is.EqualTo(distance).Within(0.2));
                Assert.That((hit.Position - shape.PointAt(hit.Distance).Position).Length, Is.LessThan(1e-9));
            }
        }

        [Test]
        public void BrokenRoads_AreSkipped()
        {
            _network.Roads.Add(new Road { Id = 50, StartNodeId = 98, EndNodeId = 99, TypeId = City });
            int road = Add(new Vec3(0, 0, 0), new Vec3(100, 0, 0));
            _network.FindRoad(road).TypeId = "missing";

            Assert.That(Index().Shape(50), Is.Null);
            Assert.That(Index().Shape(1234), Is.Null);
            Assert.That(Index().Near(new Vec2(50, 0), 10), Is.EqualTo(new[] { road }));
            Assert.That(Index().TryPick(Down(30, 1.9), out RoadHit hit));
            Assert.That(hit.RoadId, Is.EqualTo(road));
            Assert.That(Index().TryPick(Down(30, 2.1), out _), Is.False);
        }

        [Test]
        public void Near_LeavesOutFarRoads()
        {
            int near = Add(new Vec3(0, 0, 0), new Vec3(100, 0, 0));
            Add(new Vec3(0, 0, 50), new Vec3(100, 0, 50));

            Assert.That(Index().Near(new Vec2(50, 10), 12), Is.EqualTo(new[] { near }));
        }

        [Test]
        public void Refresh_ForgetsOnlyTheGivenRoads()
        {
            int moved = Add(new Vec3(0, 0, 0), new Vec3(100, 0, 0));
            int other = Add(new Vec3(0, 0, 100), new Vec3(100, 0, 100));
            RoadIndex index = Index();
            RoadShape kept = index.Shape(other);
            index.TryPick(Down(30, 0), out _);
            _network.FindNode(_network.FindRoad(moved).StartNodeId).Position = new Vec3(0, 0, 30);
            _network.FindNode(_network.FindRoad(moved).EndNodeId).Position = new Vec3(100, 0, 30);
            index.Refresh(new[] { moved });

            Assert.That(index.TryPick(Down(30, 0), out _), Is.False);
            Assert.That(index.TryPick(Down(30, 30), out _));
            Assert.That(index.Shape(other), Is.SameAs(kept));

            _network.Roads.Remove(_network.FindRoad(moved));
            index.Refresh(new[] { moved });
            Assert.That(index.TryPick(Down(30, 30), out _), Is.False);
        }

        /// <summary>目標は5 ms。遅いCIでも落ちないように、上限は大きくしてある。</summary>
        [Test]
        public void HundredKilometres_ArePickedQuickly()
        {
            for (int i = 0; i < 100; i++)
            {
                Add(Enumerable.Range(0, 11).Select(k => new Vec3(k * 100, 0, i * 100 + k % 2 * 40)).ToArray());
            }

            RoadIndex index = Index();
            index.TryPick(Down(500, 5000), out _);
            double[] times = Enumerable.Range(0, 21).Select(Measure).OrderBy(time => time).ToArray();
            TestContext.WriteLine($"100 kmの道路から探す: {times[10]:F2} ms");
            Assert.That(times[10], Is.LessThan(25));

            double Measure(int i)
            {
                var watch = Stopwatch.StartNew();
                index.TryPick(Down(500 + i, 5000), out _);
                return watch.Elapsed.TotalMilliseconds;
            }
        }

        [Test]
        public void Gap_IsMeasuredFromTheRay()
        {
            var ray = new Ray3(new Vec3(0, 10, 0), new Vec3(0, -5, 0));

            Assert.That(ray.GapTo(new Vec3(3, 0, 4)), Is.EqualTo(5).Within(1e-9));
            Assert.That(ray.GapTo(new Vec3(3, 14, 0)), Is.EqualTo(5).Within(1e-9));
            Assert.That(ray.PointAt(4).Y, Is.EqualTo(6).Within(1e-9));
        }

        private static Ray3 Down(double x, double z) => new Ray3(new Vec3(x, 50, z), new Vec3(0, -1, 0));

        private RoadIndex Index() => new RoadIndex(_network, _types);

        private int Add(params Vec3[] points) => new RoadNetworkEditor(_network, _types).AddRoad(City, points).RoadId;
    }
}
