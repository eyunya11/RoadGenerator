using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace RoadGenerator.Core.Tests
{
    /// <summary>道路の途中の横断歩道。北（+Z）へ進む道路の左は西（-X）。</summary>
    public class CrosswalkMeshTests : JunctionFixture
    {
        private MeshAssert.Triangle[] _triangles;

        /// <summary>今の道路網から、毎回作り直す。</summary>
        private new RoadIndex Index => new RoadIndex(Network, Types);

        [Test]
        public void City_HasBarsAndStopLines()
        {
            int road = Add(City, (0, 0, 0), (0, 0, 100));
            Assert.That(Editor.AddCrosswalk(road, 50).Success);
            PlacedCrosswalk placed = Index.ExtrasOf(road).Crosswalks.Single();
            Assert.That(
                new[] { placed.ClearStart, placed.Start, placed.End, placed.ClearEnd },
                Is.EqualTo(new[] { 45.55, 48, 52, 54.45 }).Within(1e-9));
            Assert.That(placed.IsVisible);

            Build(road);
            foreach (double z in new[] { 48.05, 50, 51.95 })
            {
                Assert.That(
                    Enumerable.Range(-8, 17).Where(i => IsWhite(i * 0.45, z)).Select(i => i * 0.45),
                    Is.EqualTo(new[] { -2.7, -1.8, -0.9, 0, 0.9, 1.8, 2.7 }).Within(1e-9), $"{z}");
            }

            // 停止線は、それぞれの向きの左側だけ。
            Assert.That(IsWhite(-1.5, 45.6) && IsWhite(-1.5, 45.95) && !IsWhite(1.5, 45.8));
            Assert.That(IsWhite(1.5, 54.05) && IsWhite(1.5, 54.4) && !IsWhite(-1.5, 54.2));

            // 中央線は停止線の間で消え、外側線は残る。40〜45 mと60〜65 mは塗られる。
            Assert.That(new[] { 46.5, 47.5, 52.5, 53.5 }.Any(z => IsWhite(0, z)), Is.False);
            Assert.That(IsWhite(0, 44) && IsWhite(0, 61));
            Assert.That(IsWhite(3, 47) && IsWhite(-3, 53));
        }

        [Test]
        public void Kerb_IsLowBesideTheCrosswalk()
        {
            int road = Add(City, (0, 0, 0), (0, 0, 100));
            Assert.That(Editor.AddCrosswalk(road, 50).Success);
            Build(road);
            Assert.That(KerbAt(48) && KerbAt(52));
            foreach (Vec3 point in Points(SurfaceKind.Kerb).Where(p => Math.Abs(Math.Abs(p.X) - 3.5) < 1e-3))
            {
                double away = Math.Max(0, Math.Abs(point.Z - 50) - 2);
                double top = -0.07 + 0.02 + 0.13 * Math.Min(1, away);
                Assert.That(
                    Math.Min(Math.Abs(point.Y + 0.07), Math.Abs(point.Y - top)), Is.LessThan(2e-3), $"{point}");
            }

            bool KerbAt(double z) => Points(SurfaceKind.Kerb).Any(p =>
                Math.Abs(p.Z - z) < 1e-3 && Math.Abs(p.X - 3.5) < 1e-3 && Math.Abs(p.Y + 0.05) < 1e-3);
        }

        [Test]
        public void Avenue_CutsTheMedian()
        {
            int road = Add(Avenue, (0, 0, 0), (0, 0, 100));
            Assert.That(Editor.AddCrosswalk(road, 50).Success);
            Build(road);
            Vec3[] median = Points(SurfaceKind.Median).ToArray();
            Assert.That(median.Where(p => p.Z > 48.001 && p.Z < 51.999), Is.Empty);
            foreach (double z in new[] { 48, 52 })
            {
                Assert.That(median.Any(p => Math.Abs(p.Z - z) < 1e-3));
                Assert.That(_triangles.Any(t => t.Surface == SurfaceKind.Side
                    && t.Points.All(p => Math.Abs(p.Z - z) < 1e-3 && Math.Abs(p.X) < 0.76)), $"{z}");
            }

            Assert.That(IsWhite(0, 50) && IsWhite(0.9, 50));
            Assert.That(IsWhite(4, 53), Is.False);
        }

        [Test]
        public void Mesh_IsClosed(
            [Values(City, Avenue, Residential, Rural)] string type, [Range(0, 4)] int quality, [Values] bool isBent)
        {
            int road = isBent
                ? Add(type, (0, 0, 0), (0, 2.5, 50), (50, 5, 50))
                : Add(type, (0, 0, 0), (0, 5, 100));
            if (isBent)
            {
                Editor.SetCorner(
                    road, 0, new RoadCorner { Position = new Vec3(0, 2.5, 50), Mode = CornerMode.Fixed, Radius = 25 });
            }

            Assert.That(Editor.AddCrosswalk(road, Index.Shape(road).Length / 2).Success);
            RoadMesh mesh = Build(road, new[]
            {
                MeshQuality.Realistic, MeshQuality.Realistic.AtLevel(1), MeshQuality.Realistic.AtLevel(2),
                MeshQuality.Simple, MeshQuality.Collision,
            }[quality]);
            MeshAssert.IsValid(mesh);
            MeshAssert.IsClosed(mesh, Index.Shape(road));
            Assert.That(_triangles.Any(t => t.Surface == SurfaceKind.WhiteLine), Is.EqualTo(quality < 4));
        }

        [Test]
        public void OutsideTheRoad_IsHidden_ButKept()
        {
            int road = AddThrough(City, 0);
            Assert.That(Editor.AddCrosswalk(road, 120).Success);
            Assert.That(Index.ExtrasOf(road).Crosswalks.Single().IsVisible);
            Assert.That(Warnings(road), Is.Empty);

            // 交差点の中に入る。
            int side = Add(City, (-50, 0, 20), (50, 0, 20));
            Assert.That(Index.ExtrasOf(road).Crosswalks.Single().IsVisible, Is.False);
            Assert.That(Warnings(road), Has.Length.EqualTo(1));
            Assert.That(Warnings(road)[0].Position.Z, Is.EqualTo(20).Within(1e-6));
            Assert.That(Network.Crosswalks, Has.Count.EqualTo(1));
            Editor.RemoveRoad(side);
            Assert.That(Index.ExtrasOf(road).Crosswalks.Single().IsVisible);

            // 手で書き換えたデータ。
            Network.Crosswalks[0].Distance = 500;
            Assert.That(Index.ExtrasOf(road).Crosswalks.Single().IsVisible, Is.False);
            Assert.That(Warnings(road), Has.Length.EqualTo(1));
            Build(road);
            Assert.That(IsWhite(0.9, 95), Is.False);
        }

        [Test]
        public void Objects_KeepAway_AndTheOthersStay()
        {
            int road = Add(Avenue, (0, 0, 0), (0, 0, 100));
            RoadType type = TestRoads.Type(Avenue);
            type.StreetTree.IsOn = true;
            double[] before = Trees();
            Assert.That(before.Any(z => z > 46 && z < 54));
            Assert.That(Editor.AddCrosswalk(road, 50).Success);
            Assert.That(Trees(), Is.EqualTo(before.Where(z => z < 46 || z > 54)));

            double[] Trees() => RoadObjectPlacer
                .Place(Index.Shape(road), type, Array.Empty<RoadRange>(), MeshQuality.Realistic, Index.ExtrasOf(road))
                .Select(item => item.Position.Z).ToArray();
        }

        // 停止線の外側は、真ん中から4.45 m。破線は0〜5、10〜15、…。
        [TestCase(55.25, false)]
        [TestCase(56.25, true)]
        [TestCase(39.75, false)]
        [TestCase(38.75, true)]
        public void ShortDash_IsNotDrawn(double distance, bool isDrawn)
        {
            int road = Add(City, (0, 0, 0), (0, 0, 100));
            Assert.That(Editor.AddCrosswalk(road, distance).Success);
            Build(road);

            // 前の切れ端は50〜、後ろの切れ端は〜45。
            double place = distance > 50 ? 50.4 : 44.6;
            Assert.That(IsWhite(0, place), Is.EqualTo(isDrawn));
            Assert.That(IsWhite(0, 32));
        }

        [TestCase(1.15, true)]
        [TestCase(0.65, false)]
        public void ShortDash_AtTheMouth_IsNotDrawnOnTheRoad(double length, bool isDrawn)
        {
            // 破線の終わり（始点から115 m）が、停止線の外側（12.95）からこの長さの所に来る。
            int road = Add(City, (0, 0, 12.95 + length - 115), (0, 0, 100));
            AddThrough(City, 90);
            Build(road);
            Assert.That(IsWhite(0, 12.95 + length - 0.1), Is.EqualTo(isDrawn));
        }

        [Test]
        public void SameExtras_AreEqual()
        {
            int road = AddThrough(Rural, 0);
            int side = AddThrough(Rural, 90);
            RoadExtras before = Index.ExtrasOf(road);
            Assert.That(new RoadIndex(Network, Types).ExtrasOf(road), Is.EqualTo(before));
            Assert.That(new RoadIndex(Network, Types).ExtrasOf(side), Is.Not.EqualTo(before));
            Assert.That(Editor.AddCrosswalk(road, 30).Success);
            RoadExtras after = new RoadIndex(Network, Types).ExtrasOf(road);
            Assert.That(after, Is.Not.EqualTo(before));
            Assert.That(after.GetHashCode(), Is.EqualTo(new RoadIndex(Network, Types).ExtrasOf(road).GetHashCode()));
            Assert.That(Editor.MoveCrosswalk(Network.Crosswalks[0].Id, 31).Success);
            Assert.That(new RoadIndex(Network, Types).ExtrasOf(road), Is.Not.EqualTo(after));
        }

        private PlacedWarning[] Warnings(int road) => JunctionChecker.Check(Index, new[] { road })
            .Where(warning => warning.Warning.Kind == RoadWarningKind.HiddenCrosswalk).ToArray();

        private RoadMesh Build(int roadId, MeshQuality quality = null)
        {
            Road road = Road(roadId);
            RoadMesh mesh = RoadMeshBuilder.Build(
                Index.Shape(roadId), Types.Find(road.TypeId), road.Ranges, quality ?? MeshQuality.Realistic,
                Index.ExtrasOf(roadId));
            _triangles = MeshAssert.Triangles(mesh).Select(t => new MeshAssert.Triangle(
                t.Surface, t.Points.Select(point => point + mesh.Origin).ToArray(), t.VertexNormals)).ToArray();
            return mesh;
        }

        private IEnumerable<Vec3> Points(SurfaceKind surface) =>
            _triangles.Where(t => t.Surface == surface).SelectMany(t => t.Points);

        private bool IsWhite(double x, double z) => _triangles.Where(t => t.Surface == SurfaceKind.WhiteLine)
            .Any(triangle => Enumerable.Range(0, 3).All(i => Vec2.Cross(
                (triangle.Points[(i + 1) % 3] - triangle.Points[i]).Plan,
                new Vec2(x, z) - triangle.Points[i].Plan) <= 0));
    }
}
