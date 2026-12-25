using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace RoadGenerator.Core.Tests
{
    public class JunctionMeshTests : JunctionFixture
    {
        private static readonly MeshQuality[] Qualities =
        {
            MeshQuality.Realistic, MeshQuality.Realistic.AtLevel(1), MeshQuality.Realistic.AtLevel(2),
            MeshQuality.Simple, MeshQuality.Collision,
        };

        [TestCase(City, City, 90)]
        [TestCase(Avenue, City, 90)]
        [TestCase(Avenue, Residential, 90)]
        [TestCase(City, City, 60)]
        [TestCase(Avenue, Avenue, 40)]
        [TestCase(City, Rural, 90)]
        [TestCase(Rural, Narrow, 90)]
        public void Cross_IsWhole(string first, string second, double degrees)
        {
            AddThrough(first, 0);
            AddThrough(second, degrees);
            AssertWhole(FindOne());
        }

        [TestCase(City, Residential, 90)]
        [TestCase(City, Residential, 50)]
        [TestCase(Avenue, City, 90)]
        [TestCase(Residential, Avenue, 90)]
        [TestCase(Rural, City, 120)]
        public void SideRoad_IsWhole(string main, string side, double degrees)
        {
            AddThrough(main, 0);
            AddFrom(side, degrees);
            AssertWhole(FindOne());
        }

        [Test]
        public void Ends_AreWhole()
        {
            AddEnds((City, 0), (City, 72), (Rural, 144), (Rural, 216), (Residential, 288));
            AssertWhole(FindOne());
        }

        [TestCase(Avenue, Avenue, Residential, 180, 90)]
        [TestCase(Avenue, Avenue, City, 170, 60)]
        [TestCase(Avenue, City, Residential, 180, 90)]
        [TestCase(City, Rural, City, 155, 90)]
        public void EndsInARow_AreWhole(string first, string second, string side, double degrees, double sideDegrees)
        {
            AddEnds((first, 0), (second, degrees), (side, sideDegrees));
            AssertWhole(FindOne());
        }

        [TestCase(8, City, Residential)]
        [TestCase(12, City, Residential)]
        [TestCase(16, City, Residential)]
        [TestCase(16, Avenue, City)]
        [TestCase(30, Avenue, City)]
        [TestCase(26, City, Avenue)]
        public void CloseCrossings_AreWhole(double gap, string main, string side)
        {
            AddThrough(main, 0);
            Add(side, (-100, 0, 0), (100, 0, 0));
            Add(side, (-100, 0, gap), (100, 0, gap));
            foreach (Junction junction in FindAll())
            {
                AssertWhole(junction);
            }
        }

        [Test]
        public void StaggeredSideRoads_AreWhole([Values(4, 8, 14)] double gap)
        {
            AddThrough(City, 0);
            Add(Residential, (0, 0, -gap / 2), (100, 0, -gap / 2));
            Add(Residential, (0, 0, gap / 2), (-100, 0, gap / 2));
            foreach (Junction junction in FindAll())
            {
                AssertWhole(junction);
            }
        }

        [Test]
        public void SlopingMainRoad_KeepsItsSurface()
        {
            int avenue = Add(Avenue, (0, 0, -100), (0, 10, 100));
            Add(City, (-100, 5, 0), (100, 5, 0));
            Junction junction = FindOne();
            AssertWhole(junction);

            RoadShape shape = Index.Shape(avenue);
            RoadMesh mesh = Build(junction, MeshQuality.Realistic);
            int count = 0;
            foreach (Vec3 point in Points(mesh, SurfaceKind.Asphalt).Where(point => Math.Abs(point.X) < 7))
            {
                double expected = shape.PointAt(point.Z + 100).Position.Y - 0.02 * Math.Max(0, Math.Abs(point.X) - 0.75);
                Assert.That(point.Y, Is.EqualTo(expected).Within(2e-3), $"{point}");
                count++;
            }

            Assert.That(count, Is.GreaterThan(10));
        }

        [Test]
        public void OppositeTheSideRoad_KerbAndSidewalkContinue()
        {
            AddThrough(City, 0);
            AddFrom(Residential, 90);
            RoadMesh mesh = Build(FindOne(), MeshQuality.Realistic);
            double[] kerb = Points(mesh, SurfaceKind.Kerb).Where(point => Math.Abs(point.X + 3.5) < 1e-3)
                .Select(point => point.Z).ToArray();
            Assert.That(kerb.Min(), Is.LessThan(-6));
            Assert.That(kerb.Max(), Is.GreaterThan(6));
            Assert.That(
                MeshAssert.Triangles(mesh).Where(t => t.Surface == SurfaceKind.Sidewalk && t.Points.All(p => p.X < 0))
                    .Sum(t => t.Normal.Y / 2),
                Is.EqualTo((kerb.Max() - kerb.Min()) * 1.85).Within(0.01));
        }

        [Test]
        public void NoKerbRange_WorksInsideTheJunction()
        {
            int main = AddThrough(City, 0);
            AddFrom(Residential, 90);
            Road(main).Ranges.Add(new RoadRange
            {
                Kind = RangeKind.NoKerb, Side = RoadSide.Left, Start = 96, End = 104,
            });
            AssertWhole(FindOne());

            Vec3[] kerb = Points(Build(FindOne(), MeshQuality.Realistic), SurfaceKind.Kerb, SurfaceKind.Sidewalk)
                .Where(point => Math.Abs(point.X + 3.5) < 1e-3).ToArray();
            double lowered = kerb.Where(point => Math.Abs(point.Z) < 3.5).Max(point => point.Y);
            double usual = kerb.Where(point => Math.Abs(point.Z) > 5.9).Max(point => point.Y);
            Assert.That(lowered, Is.LessThan(usual - 0.05));
        }

        [Test]
        public void SidewalkEndsAfterTheCorner_WhenTheOtherRoadHasNone()
        {
            AddThrough(City, 0);
            int rural = AddThrough(Rural, 90);
            Junction junction = FindOne();
            RoadMesh mesh = Build(junction, MeshQuality.Realistic);
            double mouth = MouthsOf(junction, rural).Min();
            Assert.That(Points(mesh, SurfaceKind.Sidewalk).Count(point => Math.Abs(point.X) > mouth - 0.5), Is.Positive);
            Assert.That(Points(mesh, SurfaceKind.Sidewalk).All(point => Math.Abs(point.X) < mouth + 1e-3));
        }

        [Test]
        public void CountryRoads_HaveNoKerb()
        {
            AddThrough(Rural, 0);
            AddThrough(Narrow, 90);
            RoadMesh mesh = Build(FindOne(), MeshQuality.Realistic);
            Assert.That(Points(mesh, SurfaceKind.Kerb, SurfaceKind.Sidewalk), Is.Empty);
        }

        [TestCase(Residential, true)]
        [TestCase(City, false)]
        public void Median_RunsThroughOnlySmallJunctions(string side, bool isThrough) =>
            CheckMedian(side, isThrough, JunctionControl.Auto);

        [TestCase(Residential, false, JunctionControl.Signal)]
        [TestCase(City, true, JunctionControl.Stop)]
        public void Median_FollowsTheChosenControl(string side, bool isThrough, JunctionControl control) =>
            CheckMedian(side, isThrough, control);

        private void CheckMedian(string side, bool isThrough, JunctionControl control)
        {
            AddThrough(Avenue, 0);
            AddThrough(side, 90);
            Editor.SetJunctionControl(Network.Crossings.Single().Id, control);
            RoadMesh mesh = Build(FindOne(), MeshQuality.Realistic);
            Assert.That(Points(mesh, SurfaceKind.Median).Any(), Is.EqualTo(isThrough));
            if (!isThrough)
            {
                // 口には、分離帯の切り口をふさぐ面がある。
                double mouth = Points(mesh, SurfaceKind.Asphalt).Max(point => point.Z);
                Assert.That(Points(mesh, SurfaceKind.Side).Any(
                    point => Math.Abs(point.X) < 0.76 && point.Y > 0.1 && Math.Abs(point.Z - mouth) < 1e-3));
            }
        }

        [Test]
        public void UnknownType_StillHasASurface()
        {
            AddThrough(City, 0);
            int unknown = AddThrough(Residential, 90);
            Road(unknown).TypeId = "nothing";
            AssertWhole(FindOne());
        }

        [Test]
        public void ShortRoads_DoNotBreakTheMesh([Values(2, 4, 6, 8, 12)] double length)
        {
            AddThrough(City, 0);
            Add(City, (-100, 0, 0), (length, 0, 0));
            foreach (MeshQuality quality in Qualities)
            {
                MeshAssert.IsValid(Build(FindOne(), quality));
            }
        }

        [Test]
        public void SameInput_GivesTheSameMesh()
        {
            AddThrough(Avenue, 0);
            AddThrough(City, 70);
            double[] first = MeshAssert.Values(Build(FindOne(), MeshQuality.Realistic));
            Assert.That(MeshAssert.Values(Build(FindOne(), MeshQuality.Realistic)), Is.EqualTo(first));
        }

        [Test]
        public void RandomEnds_AreWhole([Range(0, 9)] int part)
        {
            var random = new Random(100 + part);
            for (int i = 0; i < 50; i++)
            {
                int count = random.Next(3, 6);
                var degrees = new List<double>();
                while (degrees.Count < count)
                {
                    double next = random.NextDouble() * 360;
                    if (degrees.All(other => Math.Abs(Math.IEEERemainder(next - other, 360)) >= 30))
                    {
                        degrees.Add(next);
                    }
                }

                Use(new RoadNetwork());
                (string, double)[] ends = degrees.Select(d => (RandomType(random), d)).ToArray();
                AddEnds(ends);
                AssertWhole(FindOne(), string.Join(" ", ends), i % 5);
            }
        }

        [Test]
        public void RandomCrossings_AreWhole([Range(0, 9)] int part)
        {
            var random = new Random(200 + part);
            for (int i = 0; i < 50; i++)
            {
                Use(new RoadNetwork());
                string first = RandomType(random);
                string second = RandomType(random);
                double degrees = 30 + random.NextDouble() * 120;
                AddThrough(first, 0, 60);
                AddThrough(second, degrees, 60);
                AssertWhole(FindOne(), $"{first} {second} {degrees:F1}", i % 5);
            }
        }

        [Test]
        public void RandomEquipment_IsWhole([Range(0, 5)] int part)
        {
            var random = new Random(300 + part);
            for (int i = 0; i < 40; i++)
            {
                Use(new RoadNetwork());
                string first = RandomType(random);
                string second = RandomType(random);
                double degrees = 40 + random.NextDouble() * 100;
                int[] roads = i % 2 == 0
                    ? new[] { AddThrough(first, 0, 60), AddThrough(second, degrees, 60) }
                    : new[] { AddThrough(first, 0, 60), AddFrom(second, degrees, 60) };
                int place = Network.Crossings.Select(crossing => crossing.Id)
                    .Concat(Network.Nodes.Where(node => node.Position.Plan.Length < 0.01).Select(node => node.Id)).First();
                Editor.SetJunctionControl(place, (JunctionControl)random.Next(4));
                Editor.SetMouths((
                    from road in roads
                    from forward in new[] { true, false }
                    select (place, new MouthEdit
                    {
                        RoadId = road, LeavesForward = forward,
                        Crosswalk = (EquipmentChoice)random.Next(3), StopLine = (EquipmentChoice)random.Next(3),
                    })).ToArray());
                AssertWhole(FindOne(), $"{part}-{i} {first} {second} {degrees:F1}", i % 5);
            }
        }

        private static string RandomType(Random random) =>
            StandardRoadTypes.All[random.Next(StandardRoadTypes.All.Count)].Id;

        private RoadMesh Build(Junction junction, MeshQuality quality) =>
            JunctionMeshBuilder.Build(Index, junction, quality);

        private void AssertWhole(Junction junction)
        {
            for (int i = 0; i < Qualities.Length; i++)
            {
                AssertWhole(junction, $"画質 {i}", i);
            }
        }

        /// <summary>穴も重なりもなく、口で道路のメッシュとつながることを確かめる。</summary>
        private void AssertWhole(Junction junction, string name, int quality)
        {
            RoadMesh mesh = Build(junction, Qualities[quality]);
            MeshAssert.IsValid(mesh);
            Assert.That(mesh.Chunks, Has.Count.EqualTo(1));
            Assert.That(
                Points(mesh).All(point => (point - junction.Position).Length < 100), $"{name}: 遠くに頂点がある");

            MeshAssert.Triangle[] triangles = MeshAssert.Triangles(mesh).ToArray();
            MeshAssert.Triangle[] road = triangles.Where(t => t.Surface == SurfaceKind.Asphalt).ToArray();
            Vec3[] surface = road.SelectMany(t => t.Points).ToArray();
            IReadOnlyList<(Vec3 From, Vec3 To)> open = MeshAssert.OpenEdges(triangles);
            foreach ((Vec3 from, Vec3 to) in open)
            {
                // 反対側の辺がぴったり重なっていれば、幅がないので見えない。
                bool isShut = new[] { 0.25, 0.5, 0.75 }.Select(t => from + (to - from) * t).All(point =>
                    open.Any(other => !other.Equals((from, to)) && DistanceTo(other.From, other.To, point) < 1e-3));
                bool isLow = new[] { from, to }.All(point =>
                    surface.OrderBy(other => (other - point).Plan.Length).First().Y - point.Y > 0.1);
                bool isMouth = junction.Mouths.Any(mouth => IsOn(mouth, from + mesh.Origin) && IsOn(mouth, to + mesh.Origin));
                Assert.That(isShut || isLow || isMouth, $"{name}: {from} から {to} にすき間がある");
            }

            // 面が重なっていれば、外周で囲まれた面積より、三角形の面積の合計が大きくなる。
            double inside = MeshAssert.OpenEdges(road).Sum(edge => -Vec2.Cross(edge.From.Plan, edge.To.Plan) / 2);
            double total = road.Sum(t => t.Normal.Y / 2);
            Assert.That(total, Is.EqualTo(inside).Within(total * 1e-3), $"{name}: 路面が重なっている");
            Assert.That(total, Is.GreaterThan(20));

            foreach (JunctionMouth mouth in junction.Mouths)
            {
                AssertJoins(mesh, mouth, Qualities[quality], name);
            }
        }

        private static double DistanceTo(Vec3 from, Vec3 to, Vec3 point)
        {
            Vec3 line = to - from;
            Vec3 gap = point - from;
            double along = (gap.X * line.X + gap.Y * line.Y + gap.Z * line.Z) / (line.Length * line.Length);
            return (gap - line * Math.Max(0, Math.Min(1, along))).Length;
        }

        private void AssertJoins(RoadMesh mesh, JunctionMouth mouth, MeshQuality quality, string name)
        {
            Road road = Road(mouth.RoadId);
            RoadMesh roadMesh = RoadMeshBuilder.Build(
                Index.Shape(road.Id), Types.Find(road.TypeId), road.Ranges, quality,
                new RoadExtras(Index.GapsOf(road.Id), Array.Empty<RoadMark>()));
            Vec3[] own = Points(mesh).Where(point => IsOn(mouth, point)).ToArray();
            Vec3[] others = Points(roadMesh).Where(point => IsOn(mouth, point)).ToArray();
            Assert.That(others, Is.Not.Empty);
            foreach (Vec3 point in others)
            {
                Assert.That(
                    own.Any(other => (other - point).Length < 1e-3),
                    $"{name}: 道路 {road.Id} の {point} が、交差点の側にない");
            }

            // 歩道が角で終わるときは、切り口の頂点が増える。分離帯の切り口も、側面として張る。
            // 線を切り込むと、道路の側の辺の途中に点が増える。
            (Vec3 From, Vec3 To)[] edges = MeshAssert.Triangles(roadMesh).SelectMany(t => Enumerable.Range(0, 3)
                    .Select(i => (From: t.Points[i] + roadMesh.Origin, To: t.Points[(i + 1) % 3] + roadMesh.Origin)))
                .Where(edge => (edge.To - edge.From).Length > 1e-6 && IsOn(mouth, edge.From) && IsOn(mouth, edge.To))
                .ToArray();
            if (Types.Find(road.TypeId)?.Ground.Bands.Any(band => band.Kind == BandKind.Sidewalk) == true)
            {
                foreach (Vec3 point in Points(mesh, SurfaceKind.Asphalt, SurfaceKind.Kerb, SurfaceKind.Sidewalk)
                    .Where(point => IsOn(mouth, point)))
                {
                    Assert.That(
                        edges.Any(edge => DistanceTo(edge.From, edge.To, point) < 1e-3),
                        $"{name}: 交差点の {point} が、道路 {road.Id} の側にない");
                }
            }
        }

        private bool IsOn(JunctionMouth mouth, Vec3 point)
        {
            RoadPoint at = Index.Shape(mouth.RoadId).PointAt(mouth.Distance);
            Vec2 gap = point.Plan - at.Position.Plan;
            double width = Types.Find(Road(mouth.RoadId).TypeId)?.Ground.Bands.Sum(band => band.Width) ?? 4;
            return Math.Abs(Vec2.Dot(gap, at.Direction)) < 2e-3 && gap.Length < width / 2 + 0.01;
        }

        private static IEnumerable<Vec3> Points(RoadMesh mesh, params SurfaceKind[] surfaces) =>
            MeshAssert.Triangles(mesh).Where(t => surfaces.Length == 0 || surfaces.Contains(t.Surface))
                .SelectMany(t => t.Points).Distinct().Select(point => point + mesh.Origin);
    }
}
