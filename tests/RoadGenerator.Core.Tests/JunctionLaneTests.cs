using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace RoadGenerator.Core.Tests
{
    /// <summary>交差点の中の、車線のつながり。</summary>
    public class JunctionLaneTests : SignalFixture
    {
        private const LaneTurn Left = LaneTurn.Left;
        private const LaneTurn Straight = LaneTurn.Straight;
        private const LaneTurn Right = LaneTurn.Right;

        private Junction _junction;
        private IReadOnlyList<LaneLink> _links;

        [Test]
        public void CityCross_HasTwelveLinks()
        {
            AddThrough(City, 90);
            AddThrough(City, 0);
            Find();
            Assert.That(_links, Has.Count.EqualTo(12));
            for (int mouth = 0; mouth < 4; mouth++)
            {
                Assert.That(
                    LinksFrom(mouth), Is.EquivalentTo(new[]
                    {
                        (0, (mouth + 1) % 4, 0, Left), (0, (mouth + 2) % 4, 0, Straight),
                        (0, (mouth + 3) % 4, 0, Right),
                    }));
            }
        }

        [Test]
        public void Avenue_SplitsItsLanes()
        {
            int avenue = AddThrough(Avenue, 90);
            int city = AddThrough(City, 0);
            Find();
            foreach (int mouth in MouthsOn(_junction, avenue))
            {
                Assert.That(
                    LinksFrom(mouth), Is.EquivalentTo(new[]
                    {
                        (0, (mouth + 1) % 4, 0, Left), (0, (mouth + 2) % 4, 0, Straight),
                        (1, (mouth + 2) % 4, 1, Straight), (1, (mouth + 3) % 4, 0, Right),
                    }));
            }

            foreach (int mouth in MouthsOn(_junction, city))
            {
                Assert.That(
                    LinksFrom(mouth), Is.EquivalentTo(new[]
                    {
                        (0, (mouth + 1) % 4, 0, Left), (0, (mouth + 2) % 4, 0, Straight),
                        (0, (mouth + 3) % 4, 1, Right),
                    }));
            }
        }

        [Test]
        public void Fork_HasNoStraightFromTheBranch()
        {
            int avenue = AddThrough(Avenue, 90);
            int city = AddFrom(City, 0);
            Editor.SetJunctionControl(FindOne().Id, JunctionControl.Signal);
            Find();
            int branch = MouthsOn(_junction, city).Single();
            int next = (branch + 1) % 3;
            int before = (branch + 2) % 3;

            Assert.That(LinksFrom(branch), Is.EquivalentTo(new[] { (0, next, 0, Left), (0, before, 1, Right) }));
            Assert.That(
                LinksFrom(before),
                Is.EquivalentTo(new[] { (0, branch, 0, Left), (0, next, 0, Straight), (1, next, 1, Straight) }));
            Assert.That(
                LinksFrom(next),
                Is.EquivalentTo(new[] { (0, before, 0, Straight), (1, before, 1, Straight), (1, branch, 0, Right) }));
            Assert.That(MouthsOn(_junction, avenue), Is.EquivalentTo(new[] { next, before }));
        }

        [Test]
        public void KeptMedian_AllowsOnlyLeftTurns()
        {
            AddThrough(Avenue, 90);
            int side = AddThrough(Residential, 0);
            Find();
            Assert.That(_junction.Control, Is.Not.EqualTo(JunctionControl.Signal));
            foreach (int branch in MouthsOn(_junction, side))
            {
                Assert.That(LinksFrom(branch), Is.EquivalentTo(new[] { (0, (branch + 1) % 4, 0, Left) }));
                Assert.That(
                    _links.Where(link => link.ToMouth == branch)
                        .Select(link => (link.FromMouth, link.FromLane, link.Turn)),
                    Is.EqualTo(new[] { ((branch + 3) % 4, 0, Left) }));
            }

            Editor.SetJunctionControl(_junction.Id, JunctionControl.Signal);
            Find();
            Assert.That(LinksFrom(MouthsOn(_junction, side)[0]).Count(), Is.EqualTo(3));
        }

        [Test]
        public void OneWayBranch_OnlyLetsCarsOut()
        {
            AddThrough(City, 90);
            int branch = AddFrom(OneWay, 0);
            Find();
            int outlet = MouthsOn(_junction, branch).Single();
            Assert.That(LinksFrom(outlet), Is.Empty);
            Assert.That(_links.Count(link => link.ToMouth == outlet), Is.EqualTo(2));

            Editor.Reverse(branch);
            Find();
            Assert.That(LinksFrom(outlet).Count(), Is.EqualTo(2));
            Assert.That(_links.Count(link => link.ToMouth == outlet), Is.Zero);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void UnevenLanes_AreCountedFromTheDriversLeft(bool isReversed)
        {
            // 始点から終点へ2車線、反対へ1車線。
            int uneven = Add(Uneven, (0, 0, 100), (0, 0, -100));
            if (isReversed)
            {
                Editor.Reverse(uneven);
            }

            AddThrough(Avenue, 90);
            Find();
            foreach (LaneLink link in _links)
            {
                JunctionMouth from = _junction.Mouths[link.FromMouth];
                Vec2 center = CenterOf(from);
                double[] order = _links.Where(other => other.FromMouth == link.FromMouth)
                    .GroupBy(other => other.FromLane).OrderBy(same => same.Key)
                    .Select(same => Vec2.Dot(same.First().Path[0].Plan - center, EnteringOf(from).Left())).ToArray();
                Assert.That(order, Is.Ordered.Descending);
                Assert.That(order, Has.Length.EqualTo(from.Layout.EntryLanes.Count));
            }

            Assert.That(
                MouthsOn(_junction, uneven).Select(mouth => _junction.Mouths[mouth].Layout.EntryLanes.Count),
                Is.EquivalentTo(new[] { 1, 2 }));
            Assert.That(
                MouthsOn(_junction, uneven).Select(mouth => _junction.Mouths[mouth].Layout.ExitLanes.Count),
                Is.EquivalentTo(new[] { 1, 2 }));
            AssertPaths("");
        }

        [Test]
        public void TwoLanes_MergeIntoOne()
        {
            int[] ends = AddEnds((Avenue, 270), (City, 90), (City, 0));
            Editor.SetJunctionControl(FindOne().Id, JunctionControl.Signal);
            Find();
            int from = MouthsOn(_junction, ends[0]).Single();
            int to = MouthsOn(_junction, ends[1]).Single();

            Assert.That(
                LinksFrom(from).Where(link => link.Turn == Straight),
                Is.EquivalentTo(new[] { (0, to, 0, Straight), (1, to, 0, Straight) }));
        }

        [Test]
        public void FiveEnds_ReachEveryOtherMouth()
        {
            AddEnds((City, 0), (City, 72), (City, 144), (City, 216), (City, 288));
            Find();
            Assert.That(
                _links.Select(link => (link.FromMouth, link.ToMouth)),
                Is.EquivalentTo(
                    from a in Enumerable.Range(0, 5) from b in Enumerable.Range(0, 5) where a != b select (a, b)));
            AssertPaths("");
        }

        [Test]
        public void StandardPairs_HaveSmoothPaths(
            [Values(City, Avenue, Rural, Residential, Narrow)] string main,
            [Values(City, Avenue, Rural, Residential, Narrow)] string side)
        {
            foreach (bool isThrough in new[] { true, false })
            {
                foreach (double degrees in new[] { 90.0, 60, 125 })
                {
                    Use(new RoadNetwork());
                    AddThrough(main, 0);
                    if (isThrough)
                    {
                        AddThrough(side, degrees);
                    }
                    else
                    {
                        AddFrom(side, degrees);
                    }

                    Find();
                    AssertPaths($"{main} {side} {degrees} {isThrough}");
                }
            }
        }

        [Test]
        public void MergedForks_HaveSmoothPaths([Values(0, 180)] double degrees, [Values(12, 18)] double distance)
        {
            AddThrough(City, 90);
            Add(City, (0, 0, 0), (0, 0, 100));
            Vec2 end = new Vec2(0, 100).Rotate(degrees * Math.PI / 180);
            Add(City, (distance, 0, 0), (distance + end.X, 0, end.Z));
            Find();
            Assert.That(_junction.Mouths, Has.Count.EqualTo(4));
            AssertPaths("");
        }

        [Test]
        public void RandomSlopes_FollowTheSurface([Range(0, 11)] int part)
        {
            var random = new Random(500 + part);
            string[] types = { City, Avenue, Rural, Residential, Narrow };
            for (int i = 0; i < 50; i++)
            {
                Use(new RoadNetwork());
                var degrees = new List<double>();
                int count = random.Next(3, 6);
                while (degrees.Count < count)
                {
                    double next = random.NextDouble() * 360;
                    if (degrees.All(other => Math.Abs(Math.IEEERemainder(next - other, 360)) >= 45))
                    {
                        degrees.Add(next);
                    }
                }

                // 100 mで6 mまでの坂。同じ種類の2本が1本につながらないように、種類はあとで決める。
                int[] roads = degrees.Select((angle, j) =>
                {
                    (double x, _, double z) = At(angle, 100);
                    return Add(j % 2 == 0 ? City : Rural, (0, 0, 0), (x, random.NextDouble() * 12 - 6, z));
                }).ToArray();
                foreach (int road in roads)
                {
                    Road(road).TypeId = types[random.Next(types.Length)];
                }

                Find();

                // 600個のうち1個だけ、突き出した縁石の角を0.4 mほどかすめる。
                AssertPaths(0.5, $"{part}-{i} {string.Join(" ", degrees.Select(d => d.ToString("F0")))}");
            }
        }

        private void Find()
        {
            _junction = FindOne();
            _links = JunctionLanes.Find(_junction);
        }

        private IEnumerable<(int Lane, int ToMouth, int ToLane, LaneTurn Turn)> LinksFrom(int mouth) =>
            _links.Where(link => link.FromMouth == mouth)
                .Select(link => (link.FromLane, link.ToMouth, link.ToLane, link.Turn));

        /// <summary>車線の中央から中央へ、車道の上をなめらかに通るか。</summary>
        private void AssertPaths(string name) => AssertPaths(0, name);

        /// <param name="outside">車道の外へはみ出してよい長さ。</param>
        private void AssertPaths(double outside, string name)
        {
            RoadMesh mesh = JunctionMeshBuilder.Build(Index, _junction, MeshQuality.Collision);
            MeshAssert.Triangle[] road = MeshAssert.Triangles(mesh)
                .Where(triangle => triangle.Surface == SurfaceKind.Asphalt).ToArray();
            foreach (LaneLink link in _links)
            {
                string text = $"{name}: {link.FromMouth}の{link.FromLane} → {link.ToMouth}の{link.ToLane}";
                JunctionMouth from = _junction.Mouths[link.FromMouth];
                JunctionMouth to = _junction.Mouths[link.ToMouth];
                IReadOnlyList<Vec3> path = link.Path;
                AssertEnd(from, from.Layout.EntryLanes, path[0], path[1], path[2], text);
                AssertEnd(to, to.Layout.ExitLanes, path[^1], path[^2], path[^3], text);
                for (int i = 1; i < path.Count; i++)
                {
                    Assert.That((path[i] - path[i - 1]).Length, Is.InRange(1e-6, 1 + 1e-6), text);
                }

                foreach (Vec3 point in path.Skip(1).Take(path.Count - 2))
                {
                    double? height = HeightAt(road, point - mesh.Origin);
                    if (height == null)
                    {
                        Assert.That(
                            outside > 0 && Enumerable.Range(0, 16).Any(i => HeightAt(
                                road, point - mesh.Origin
                                    + new Vec3(new Vec2(outside, 0).Rotate(i * Math.PI / 8), 0)) != null),
                            $"{text}: {point} が車道の外");
                        continue;
                    }

                    Assert.That(point.Y - mesh.Origin.Y, Is.EqualTo(height.Value).Within(0.05), $"{text}: {point}");
                }
            }
        }

        private void AssertEnd(
            JunctionMouth mouth, IReadOnlyList<(double Left, double Right)> lanes, Vec3 point, Vec3 next, Vec3 third,
            string text)
        {
            RoadPoint at = Index.Shape(mouth.RoadId).PointAt(mouth.Distance);
            Assert.That(
                lanes.Min(lane => (at.Position.Plan + at.Direction.Left() * ((lane.Left + lane.Right) / 2)
                    - point.Plan).Length),
                Is.LessThan(0.01), text);

            // 曲線を点で区切っているので、端の線分は、次の線分までに曲がる角度の半分だけずれる。
            Vec2 step = (next - point).Plan;
            double bend = DegreesBetween(step, (third - next).Plan) / 2;
            Assert.That(DegreesBetween(step, EnteringOf(mouth)), Is.LessThan(1 + bend), text);
        }

        private static double DegreesBetween(Vec2 a, Vec2 b) =>
            Math.Abs(Math.Atan2(Vec2.Cross(a, b), Vec2.Dot(a, b))) * 180 / Math.PI;

        private Vec2 CenterOf(JunctionMouth mouth) =>
            Index.Shape(mouth.RoadId).PointAt(mouth.Distance).Position.Plan;

        private Vec2 EnteringOf(JunctionMouth mouth) =>
            Index.Shape(mouth.RoadId).PointAt(mouth.Distance).Direction * (mouth.LeavesForward ? -1 : 1);

        /// <returns>どの三角形の上でもなければ null。</returns>
        private static double? HeightAt(IEnumerable<MeshAssert.Triangle> triangles, Vec3 point)
        {
            const double Edge = 1e-3;
            foreach (MeshAssert.Triangle triangle in triangles)
            {
                Vec3 a = triangle.Points[0];
                Vec2 ab = (triangle.Points[1] - a).Plan;
                Vec2 ac = (triangle.Points[2] - a).Plan;
                double area = Vec2.Cross(ab, ac);
                double u = Vec2.Cross((point - a).Plan, ac) / area;
                double v = Vec2.Cross(ab, (point - a).Plan) / area;
                if (Math.Abs(area) > 1e-9 && u >= -Edge && v >= -Edge && u + v <= 1 + Edge)
                {
                    return a.Y + u * (triangle.Points[1].Y - a.Y) + v * (triangle.Points[2].Y - a.Y);
                }
            }

            return null;
        }
    }
}
