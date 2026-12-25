using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace RoadGenerator.Core.Tests
{
    /// <summary>路面に切り込む線。</summary>
    public class RoadMarkTests
    {
        private const string City = "city-two-lane";
        private const string Avenue = "city-avenue";
        private const string Narrow = "rural-narrow";

        [Test]
        public void Mark_TakesItsAreaFromTheAsphalt()
        {
            RoadType type = TestRoads.Type(Narrow);
            RoadShape shape = TestRoads.Straight(type);
            RoadMesh before = Build(shape, type, MeshQuality.Simple);
            RoadMesh after = Build(shape, type, MeshQuality.Simple, Across(shape, 33, 4, 0.7, 0.45));

            Assert.That(Area(after, SurfaceKind.WhiteLine) - Area(before, SurfaceKind.WhiteLine), Is.EqualTo(1.8).Within(1e-4));
            Assert.That(Area(before, SurfaceKind.Asphalt) - Area(after, SurfaceKind.Asphalt), Is.EqualTo(1.8).Within(1e-4));
            CheckWhole(before, after, shape);
        }

        [Test]
        public void Surface_IsTheOneOfTheMark()
        {
            RoadType type = TestRoads.Type(Narrow);
            RoadShape shape = TestRoads.Straight(type);
            RoadMesh mesh = Build(
                shape, type, MeshQuality.Simple, Across(shape, 33, 4, 0.7, 0.45, 0, SurfaceKind.OrangeLine));
            Assert.That(Area(mesh, SurfaceKind.OrangeLine), Is.EqualTo(1.8).Within(1e-4));
            Assert.That(Area(mesh, SurfaceKind.WhiteLine), Is.Zero);
        }

        [Test]
        public void SlopeAndCurve_KeepTheSurface([Values(City, Avenue)] string id)
        {
            RoadType type = TestRoads.Type(id);
            RoadShape shape = TestRoads.Winding(type);
            RoadMark[] marks = Enumerable.Range(0, 12)
                .Select(i => Across(shape, 12 + 22.3 * i, 4, i % 5 - 2, 0.45, 0.1 * i)).ToArray();
            RoadMesh before = Build(shape, type, MeshQuality.Realistic);
            RoadMesh after = Build(shape, type, MeshQuality.Realistic, marks);

            CheckWhole(before, after, shape);
            Assert.That(Area(after, SurfaceKind.WhiteLine), Is.GreaterThan(Area(before, SurfaceKind.WhiteLine) + 10));
            MeshAssert.Triangle[] surface = MeshAssert.Triangles(before)
                .Where(triangle => triangle.Surface == SurfaceKind.Asphalt).ToArray();
            var known = new HashSet<Vec3>(surface.SelectMany(triangle => triangle.Points));
            Vec3[] added = MeshAssert.Triangles(after)
                .Where(triangle => triangle.Surface == SurfaceKind.Asphalt)
                .SelectMany(triangle => triangle.Points).Distinct().Where(point => !known.Contains(point)).ToArray();
            Assert.That(added, Is.Not.Empty);
            foreach (Vec3 point in added)
            {
                Assert.That(surface.Any(triangle => IsOn(triangle, point)), $"{point} が元の面から離れている");
            }
        }

        [Test]
        public void SpecialPlaces_LeaveNoGap([Values(0, 1, 2, 3, 4)] int place)
        {
            RoadType type = TestRoads.Type(City);
            RoadShape shape = TestRoads.Straight(type, 230);
            RoadMark mark = place switch
            {
                // 破線の境目の頂点を通る。
                0 => Across(shape, 50, 4, 0.075, 0.45),

                // 線の縁と、断面の線に重なる。
                1 => Across(shape, 47.5, 5, 0.3, 0.45),

                // 車道の縁からはみ出す。
                2 => Across(shape, 33, 4, 3.4, 0.6, 0.3),

                // 道路の端からはみ出す。
                3 => Across(shape, 0, 4, 1, 0.45, 0.2),

                // メッシュの区切りをまたぐ。
                _ => Across(shape, 100.3, 4, 1.4, 0.45, 0.5),
            };
            RoadMesh before = Build(shape, type, MeshQuality.Realistic);
            RoadMesh after = Build(shape, type, MeshQuality.Realistic, mark);
            CheckWhole(before, after, shape);
            Assert.That(Area(after, SurfaceKind.WhiteLine), Is.GreaterThan(Area(before, SurfaceKind.WhiteLine) + 0.1));
        }

        [Test]
        public void Nothing_ChangesWithoutMarks()
        {
            RoadType type = TestRoads.Type(City);
            RoadShape shape = TestRoads.Winding(type);
            RoadMesh before = Build(shape, type, MeshQuality.Realistic);
            Assert.That(
                MeshAssert.Values(RoadMeshBuilder.Build(
                    shape, type, Array.Empty<RoadRange>(), MeshQuality.Realistic, RoadExtras.None)),
                Is.EqualTo(MeshAssert.Values(before)));

            // 路面のない所の線。1つは、路面を囲む箱の中にある。
            RoadMark[] marks = { Across(shape, 40, 4, 60, 0.45), Across(shape, 150, 4, 12, 0.45) };
            Assert.That(
                MeshAssert.Values(Build(shape, type, MeshQuality.Realistic, marks)),
                Is.EqualTo(MeshAssert.Values(before)));
        }

        [Test]
        public void OverlappingMarks_KeepTheFirstColour()
        {
            RoadType type = TestRoads.Type(Narrow);
            RoadShape shape = TestRoads.Straight(type);
            RoadMesh before = Build(shape, type, MeshQuality.Simple);
            RoadMesh mesh = Build(
                shape, type, MeshQuality.Simple, Across(shape, 33, 4, 0, 1),
                Across(shape, 33, 1, 0, 2, 0, SurfaceKind.OrangeLine));
            Assert.That(Area(mesh, SurfaceKind.WhiteLine), Is.EqualTo(4).Within(1e-4));
            Assert.That(Area(mesh, SurfaceKind.OrangeLine), Is.EqualTo(1).Within(1e-4));
            CheckWhole(before, mesh, shape);
        }

        [Test]
        public void RandomMarks_LeaveNoGap([Range(0, 5)] int part)
        {
            var random = new Random(part);
            for (int i = 0; i < 50; i++)
            {
                RoadType type = TestRoads.Type(new[] { City, Avenue, Narrow }[i % 3]);
                RoadShape shape = TestRoads.Shape(
                    type, new Vec3(0, 0, 0), new Vec3(30, 1.5, 0), new Vec3(30 + random.Next(5, 30), 0, 40));
                MeshQuality quality = i % 2 == 0 ? MeshQuality.Realistic : MeshQuality.Simple;
                quality.ChunkLength = 17;
                RoadMark[] marks = Enumerable.Range(0, 4).Select(_ => Across(
                    shape, random.NextDouble() * shape.Length, 0.2 + random.NextDouble() * 4,
                    random.NextDouble() * 8 - 4, 0.1 + random.NextDouble() * 2, random.NextDouble() * Math.PI)).ToArray();
                CheckWhole(Build(shape, type, quality), Build(shape, type, quality, marks), shape);
            }
        }

        /// <summary>道路に沿った長さと、横の幅で決めた四角。</summary>
        /// <param name="turn">左回りに回す角度。</param>
        private static RoadMark Across(
            RoadShape shape, double distance, double length, double left, double width, double turn = 0,
            SurfaceKind surface = SurfaceKind.WhiteLine)
        {
            PlanPoint point = shape.Plan.PointAt(distance);
            Vec2 along = point.Direction.Rotate(turn) * (length / 2);
            Vec2 across = point.Direction.Rotate(turn).Left() * (width / 2);
            Vec2 middle = point.Offset(left);
            return new RoadMark(
                middle - along + across, middle - along - across, middle + along - across, middle + along + across, surface);
        }

        private static RoadMesh Build(RoadShape shape, RoadType type, MeshQuality quality, params RoadMark[] marks) =>
            RoadMeshBuilder.Build(
                shape, type, Array.Empty<RoadRange>(), quality, new RoadExtras(Array.Empty<RoadGap>(), marks));

        private static double Area(RoadMesh mesh, params SurfaceKind[] surfaces) => MeshAssert.TopArea(mesh, surfaces);

        private static void CheckWhole(RoadMesh before, RoadMesh after, RoadShape shape)
        {
            MeshAssert.IsValid(after);
            MeshAssert.IsClosed(after, shape);
            Assert.That(Area(after), Is.EqualTo(Area(before)).Within(1e-3));
        }

        private static bool IsOn(MeshAssert.Triangle triangle, Vec3 point)
        {
            Vec3 normal = triangle.Normal;
            if (Math.Abs(Dot(normal, point - triangle.Points[0])) > 1e-4 * normal.Length)
            {
                return false;
            }

            return Enumerable.Range(0, 3).All(i =>
            {
                Vec2 edge = (triangle.Points[(i + 1) % 3] - triangle.Points[i]).Plan;
                return Vec2.Cross(edge, (point - triangle.Points[i]).Plan) <= 1e-4 * edge.Length;
            });
        }

        private static double Dot(Vec3 a, Vec3 b) => a.X * b.X + a.Y * b.Y + a.Z * b.Z;
    }
}
