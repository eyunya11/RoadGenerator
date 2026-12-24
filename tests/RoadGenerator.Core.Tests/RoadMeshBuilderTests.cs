using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace RoadGenerator.Core.Tests
{
    public class RoadMeshBuilderTests
    {
        private static readonly RoadRange[] NoRanges = Array.Empty<RoadRange>();

        private static IEnumerable<string> TypeIds => StandardRoadTypes.All.Select(t => t.Id);

        [Test]
        public void Areas_MatchTheSection()
        {
            RoadMesh narrow = Build("rural-narrow", MeshQuality.Simple);
            RoadMesh twoLane = Build("rural-two-lane", MeshQuality.Simple);

            Assert.That(MeshAssert.TopArea(narrow, SurfaceKind.Asphalt), Is.EqualTo(300).Within(0.01));
            Assert.That(MeshAssert.TopArea(twoLane, SurfaceKind.WhiteLine), Is.EqualTo(37.5).Within(0.01));
            Assert.That(MeshAssert.TopArea(twoLane), Is.EqualTo(700).Within(0.01));
        }

        [TestCaseSource(nameof(TypeIds))]
        public void WindingRoad_IsClosedAndFacesUp(string id)
        {
            RoadType type = TestRoads.Type(id);
            RoadShape shape = TestRoads.Winding(type);
            foreach (MeshQuality quality in new[]
                { MeshQuality.Realistic, MeshQuality.Simple, MeshQuality.Collision, MeshQuality.Realistic.AtLevel(2) })
            {
                RoadMesh mesh = RoadMeshBuilder.Build(shape, type, NoRanges, quality);

                MeshAssert.IsValid(mesh);
                MeshAssert.IsClosed(mesh, shape);
            }
        }

        [Test]
        public void PinchedCorner_StillFacesUp([Values(3, 30)] double firstLeg)
        {
            RoadType type = TestRoads.Type("city-two-lane");
            RoadShape shape = TestRoads.Shape(
                type, new Vec3(3 - firstLeg, 0, 0), new Vec3(3, 0, 0), new Vec3(3, 0, 3));

            Assert.That(shape.Plan.Corners[0].Issue, Is.EqualTo(CornerIssue.Pinched));
            MeshAssert.IsValid(RoadMeshBuilder.Build(shape, type, NoRanges, MeshQuality.Realistic));
        }

        [Test]
        public void PinchedFreeCorner_StillFacesUp()
        {
            RoadType type = TestRoads.Type("city-two-lane");
            var corner = new RoadCorner
            {
                Position = new Vec3(50, 0, 0),
                Mode = CornerMode.Free,
                StartLength = 12,
                StartHandle = 0.5,
                EndHandle = 2,
                EndLength = 5,
            };
            RoadShape shape = TestRoads.Shape(type, new Vec3(0, 0, 0), new[] { corner }, new Vec3(50, 0, 50));

            Assert.That(shape.Plan.Corners[0].Issue, Is.EqualTo(CornerIssue.Pinched));
            MeshAssert.IsValid(RoadMeshBuilder.Build(shape, type, NoRanges, MeshQuality.Realistic));
        }

        [Test]
        public void PinchedCorner_KeepsTheFullWidthAwayFromTheCorner()
        {
            RoadType type = TestRoads.Type("city-two-lane");
            RoadShape shape = TestRoads.Shape(type, new Vec3(-47, 0, 0), new Vec3(3, 0, 0), new Vec3(3, 0, 3));
            RoadMesh mesh = RoadMeshBuilder.Build(shape, type, NoRanges, MeshQuality.Simple);

            // 円は (0,3) が中心。始点から44.5 mまでは全幅の11 m。そこから47 mまでで、左が5.5 mから3 mへ狭まる。
            Assert.That(AreaBetween(mesh, 0, 44.5), Is.EqualTo(44.5 * 11).Within(0.05));
            Assert.That(AreaBetween(mesh, 44.5, 47), Is.EqualTo(2.5 * 5.5 + 2.5 * (5.5 + 3) / 2).Within(0.01));
        }

        [TestCase(0, 0, 50, 0, 100, 0)]
        [TestCase(0, 0, 50, 5, 100, 0)]
        [TestCase(3, 7, 33, 47, 63, 87)]
        public void CornerOnAStraightLine_IsClosedAndFacesUp(
            double x0, double z0, double x1, double z1, double x2, double z2)
        {
            // 2つ目は、上から見て一直線で、坂だけが変わる形にする。
            double height = z1 == 5 ? 5 : 0;
            z1 = z1 == 5 ? 0 : z1;
            RoadType type = TestRoads.Type("city-two-lane");
            RoadShape shape = TestRoads.Shape(
                type, new Vec3(x0, 0, z0), new Vec3(x1, height, z1), new Vec3(x2, 0, z2));
            foreach (MeshQuality quality in new[] { MeshQuality.Realistic, MeshQuality.Simple, MeshQuality.Collision })
            {
                RoadMesh mesh = RoadMeshBuilder.Build(shape, type, NoRanges, quality);

                MeshAssert.IsValid(mesh);
                MeshAssert.IsClosed(mesh, shape);
            }
        }

        [TestCase(4)]
        [TestCase(8)]
        [TestCase(12)]
        public void NarrowSBend_DoesNotOverlapItself(double shift)
        {
            RoadType type = TestRoads.Type("city-two-lane");
            RoadShape shape = TestRoads.Shape(
                type, new Vec3(0, 0, 0), new Vec3(40, 0, 0), new Vec3(40, 0, shift), new Vec3(80, 0, shift));
            RoadMesh mesh = RoadMeshBuilder.Build(shape, type, NoRanges, MeshQuality.Simple);

            Assert.That(OverlappedArea(mesh, 20, 60, -10, shift + 10), Is.LessThan(1));
        }

        [Test]
        public void TinyLegAtTheEnd_DoesNotNarrowTheLongLeg()
        {
            RoadType type = TestRoads.Type("city-two-lane");
            RoadMesh wobble = Mesh(new Vec3(0, 0, 0), new Vec3(300, 0, 0), new Vec3(299.5, 0, 0.05));
            RoadMesh hook = Mesh(
                new Vec3(0, 0, 0), new Vec3(300, 0, 0), new Vec3(300, 0, 20), new Vec3(299.5, 0, 0.5));

            Assert.That(AreaBetween(wobble, 0, 290), Is.EqualTo(290 * 11).Within(0.1));
            Assert.That(AreaBetween(hook, 0, 275), Is.EqualTo(275 * 11).Within(0.1));

            RoadMesh Mesh(params Vec3[] points) =>
                RoadMeshBuilder.Build(TestRoads.Shape(type, points), type, NoRanges, MeshQuality.Simple);
        }

        [TestCase("city-two-lane", 0)]
        [TestCase("city-two-lane", 20)]
        [TestCase("residential", 0)]
        [TestCase("residential", 60)]
        public void FoldedRoad_StillFacesUp(string id, double end)
        {
            RoadType type = TestRoads.Type(id);
            foreach (double side in new[] { 0, 0.5, -0.5 })
            {
                RoadShape shape = TestRoads.Shape(
                    type, new Vec3(0, 0, 0), new Vec3(100, 0, 0), new Vec3(end, 0, side));

                MeshAssert.IsValid(RoadMeshBuilder.Build(shape, type, NoRanges, MeshQuality.Realistic));
            }
        }

        [Test]
        public void Chunks_AreAHundredMetresLong()
        {
            RoadType type = TestRoads.Type("city-two-lane");
            RoadMesh mesh = RoadMeshBuilder.Build(TestRoads.Straight(type, 250), type, NoRanges, MeshQuality.Realistic);

            Assert.That(mesh.Chunks.Select(c => c.StartDistance), Is.EqualTo(new[] { 0.0, 100, 200 }).Within(1e-9));
            Assert.That(mesh.Chunks.Select(c => c.EndDistance), Is.EqualTo(new[] { 100.0, 200, 250 }).Within(1e-9));
            Assert.That(PointsAt(mesh.Chunks[0], 100), Is.EquivalentTo(PointsAt(mesh.Chunks[1], 100)));
            Assert.That(PointsAt(mesh.Chunks[0], 100), Is.Not.Empty);
        }

        [Test]
        public void FarAwayRoad_KeepsItsShape()
        {
            RoadType type = TestRoads.Type("city-two-lane");
            double far = 100000.1;
            Vec3[] points = { new Vec3(0, 0, 0), new Vec3(60, 2, 0), new Vec3(60, 0, 60) };
            RoadMesh near = RoadMeshBuilder.Build(TestRoads.Shape(type, points), type, NoRanges, MeshQuality.Realistic);
            RoadMesh moved = RoadMeshBuilder.Build(
                TestRoads.Shape(type, points.Select(p => new Vec3(p.X + far, p.Y, p.Z + far)).ToArray()),
                type, NoRanges, MeshQuality.Realistic);

            Assert.That(moved.Origin.X, Is.EqualTo(far));
            Assert.That(MeshAssert.Values(moved), Is.EqualTo(MeshAssert.Values(near)).Within(1e-3));
        }

        [Test]
        public void KerbTop_IsAtTheRightHeight()
        {
            double top = MeshAssert.Triangles(Build("city-two-lane", MeshQuality.Realistic))
                .Where(t => t.Surface == SurfaceKind.Kerb).SelectMany(t => t.Points).Max(p => p.Y);

            Assert.That(top, Is.EqualTo(0.08).Within(1e-5));
        }

        [Test]
        public void Levels_GetCoarser()
        {
            RoadType type = TestRoads.Type("city-two-lane");
            RoadShape shape = TestRoads.Winding(type);
            int[] counts = Enumerable.Range(0, 3)
                .Select(level => RoadMeshBuilder.Build(shape, type, NoRanges, MeshQuality.Realistic.AtLevel(level)))
                .Select(MeshAssert.TriangleCount).ToArray();

            Assert.That(counts[0], Is.GreaterThan(counts[1]));
            Assert.That(counts[1], Is.GreaterThan(counts[2]));
        }

        [Test]
        public void Collision_HasNoLines()
        {
            RoadMesh mesh = Build("city-two-lane", MeshQuality.Collision);
            SurfaceKind[] surfaces = mesh.Chunks.SelectMany(c => c.Parts).Select(p => p.Surface).Distinct().ToArray();

            Assert.That(surfaces, Does.Not.Contain(SurfaceKind.WhiteLine).And.Not.Contain(SurfaceKind.OrangeLine));
            Assert.That(surfaces, Does.Contain(SurfaceKind.Side).And.Contain(SurfaceKind.Kerb));
            Assert.That(MeshAssert.TopArea(mesh), Is.EqualTo(1100).Within(0.01));
        }

        [Test]
        public void SameInput_GivesTheSameMesh()
        {
            RoadType type = TestRoads.Type("city-avenue");

            Assert.That(
                MeshAssert.Values(RoadMeshBuilder.Build(TestRoads.Winding(type), type, NoRanges, MeshQuality.Realistic)),
                Is.EqualTo(MeshAssert.Values(
                    RoadMeshBuilder.Build(TestRoads.Winding(type), type, NoRanges, MeshQuality.Realistic))));
        }

        [Test]
        public void RoadWithoutLength_HasNoChunks()
        {
            RoadType type = TestRoads.Type("residential");

            Assert.That(
                RoadMeshBuilder.Build(TestRoads.Straight(type, 0), type, NoRanges, MeshQuality.Realistic).Chunks, Is.Empty);
        }

        [Test]
        public void InvalidType_FallsBackToTheMissingType()
        {
            RoadType type = TestRoads.Type("city-two-lane");
            RoadShape shape = TestRoads.Straight(type);
            type.Ground.Bands[2].Width = 0;

            Assert.That(
                MeshAssert.TopArea(RoadMeshBuilder.Build(shape, type, NoRanges, MeshQuality.Simple)),
                Is.EqualTo(400).Within(0.01));
        }

        private static double AreaBetween(RoadMesh mesh, double from, double to) =>
            MeshAssert.Triangles(mesh)
                .Where(t => t.Normal.Y > 1e-9 && t.Points.All(p => p.X > from - 1e-3 && p.X < to + 1e-3))
                .Sum(t => t.Normal.Y / 2);

        private static RoadMesh Build(string id, MeshQuality quality)
        {
            RoadType type = TestRoads.Type(id);
            return RoadMeshBuilder.Build(TestRoads.Straight(type), type, NoRanges, quality);
        }

        private static (float, float, float)[] PointsAt(RoadMeshChunk chunk, float x)
        {
            var points = new HashSet<(float, float, float)>();
            foreach (RoadMeshPart part in chunk.Parts)
            {
                for (int i = 0; i < part.Positions.Length; i += 3)
                {
                    if (Math.Abs(part.Positions[i] - x) < 1e-4)
                    {
                        points.Add((part.Positions[i], part.Positions[i + 1], part.Positions[i + 2]));
                    }
                }
            }

            return points.ToArray();
        }

        /// <summary>上から見て、2枚以上の面が重なっている面積。</summary>
        private static double OverlappedArea(RoadMesh mesh, double minX, double maxX, double minZ, double maxZ)
        {
            const double Step = 0.2;
            var triangles = new List<Vec2[]>();
            foreach (RoadMeshPart part in mesh.Chunks.SelectMany(c => c.Parts).Where(p => p.Surface != SurfaceKind.Side))
            {
                for (int i = 0; i < part.Indices.Length; i += 3)
                {
                    triangles.Add(Enumerable.Range(i, 3).Select(k => part.Indices[k] * 3)
                        .Select(v => new Vec2(part.Positions[v], part.Positions[v + 2])).ToArray());
                }
            }

            int overlapped = 0;
            for (double x = minX + 0.0371; x < maxX; x += Step)
            {
                List<Vec2[]> near = triangles.Where(t => t.Min(p => p.X) <= x && t.Max(p => p.X) >= x).ToList();
                for (double z = minZ + 0.0533; z < maxZ; z += Step)
                {
                    var point = new Vec2(x, z);
                    overlapped += near.Count(t => IsInside(t, point)) > 1 ? 1 : 0;
                }
            }

            return overlapped * Step * Step;

            static bool IsInside(Vec2[] t, Vec2 point)
            {
                double a = Vec2.Cross(t[1] - t[0], point - t[0]);
                double b = Vec2.Cross(t[2] - t[1], point - t[1]);
                double c = Vec2.Cross(t[0] - t[2], point - t[2]);
                return (a > 0 && b > 0 && c > 0) || (a < 0 && b < 0 && c < 0);
            }
        }
    }
}
