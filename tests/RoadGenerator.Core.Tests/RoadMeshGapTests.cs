using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace RoadGenerator.Core.Tests
{
    public class RoadMeshGapTests
    {
        private static readonly RoadRange[] NoRanges = Array.Empty<RoadRange>();
        private static readonly RoadType Type = TestRoads.Type("rural-two-lane");
        private static readonly RoadShape Straight = TestRoads.Shape(Type, new Vec3(0, 0, 0), new Vec3(100, 0, 0));

        private static IEnumerable<MeshQuality> Qualities => new[]
        {
            MeshQuality.Realistic, MeshQuality.Realistic.AtLevel(1), MeshQuality.Realistic.AtLevel(2),
            MeshQuality.Simple, MeshQuality.Collision,
        };

        [TestCaseSource(nameof(Qualities))]
        public void Gap_HasNoMesh(MeshQuality quality)
        {
            RoadMesh whole = Build(quality);
            RoadMesh mesh = Build(quality, (40, 60));
            Assert.That(mesh.Chunks, Has.Count.EqualTo(1));
            double[] along = Along(mesh);

            MeshAssert.IsValid(mesh);
            Assert.That(along.Where(x => x > 40.001 && x < 59.999), Is.Empty);
            Assert.That(along.Any(x => Math.Abs(x - 40) < 1e-4));
            Assert.That(along.Any(x => Math.Abs(x - 60) < 1e-4));
            Assert.That(
                MeshAssert.TopArea(mesh), Is.EqualTo(MeshAssert.TopArea(whole) * 0.8).Within(0.01));
            Assert.That(
                MeshAssert.TopArea(mesh, SurfaceKind.WhiteLine),
                Is.EqualTo(MeshAssert.TopArea(whole, SurfaceKind.WhiteLine) * 0.8).Within(0.01));
        }

        [Test]
        public void Mouths_HaveNoCap()
        {
            RoadMesh mesh = Build(MeshQuality.Realistic, (40, 60));
            Assert.That(CapsAt(mesh, 40), Is.Zero);
            Assert.That(CapsAt(mesh, 60), Is.Zero);
            Assert.That(CapsAt(mesh, 0), Is.Positive);
            Assert.That(CapsAt(mesh, 100), Is.Positive);
        }

        [Test]
        public void GapAtTheStart_LeavesNothingThere()
        {
            RoadMesh mesh = Build(MeshQuality.Realistic, (0, 30));
            Assert.That(Along(mesh).Min(), Is.EqualTo(30).Within(1e-4));
            Assert.That(CapsAt(mesh, 30), Is.Zero);
            Assert.That(CapsAt(mesh, 100), Is.Positive);
        }

        [Test]
        public void GapAtTheEnd_LeavesNothingThere()
        {
            RoadMesh mesh = Build(MeshQuality.Realistic, (70, 100));
            Assert.That(Along(mesh).Max(), Is.EqualTo(70).Within(1e-4));
            Assert.That(CapsAt(mesh, 70), Is.Zero);
        }

        [Test]
        public void WholeRoad_CanBeAGap() =>
            Assert.That(Build(MeshQuality.Realistic, (0, 100)).Chunks, Is.Empty);

        [Test]
        public void BetweenTwoGaps_TheRoadRemains()
        {
            double[] along = Along(Build(MeshQuality.Realistic, (0, 33), (44, 100)));
            Assert.That(along.Min(), Is.EqualTo(33).Within(1e-4));
            Assert.That(along.Max(), Is.EqualTo(44).Within(1e-4));
        }

        [Test]
        public void OutsideTheGap_NothingMoves()
        {
            var whole = new HashSet<(double, double, double)>(Points(Build(MeshQuality.Realistic)));
            foreach ((double X, double, double) point in Points(Build(MeshQuality.Realistic, (42, 61))))
            {
                Assert.That(
                    whole.Contains(point) || Math.Abs(point.X - 42) < 1e-4 || Math.Abs(point.X - 61) < 1e-4,
                    $"{point} が元の位置にない");
            }
        }

        [Test]
        public void WithoutGaps_IsTheSameAsBefore()
        {
            RoadType type = TestRoads.Type("city-avenue");
            RoadShape shape = TestRoads.Winding(type);
            RoadMesh before = RoadMeshBuilder.Build(shape, type, NoRanges, MeshQuality.Realistic);
            RoadMesh after = RoadMeshBuilder.Build(
                shape, type, NoRanges, MeshQuality.Realistic, RoadExtras.None);
            Assert.That(MeshAssert.Values(after), Is.EqualTo(MeshAssert.Values(before)));
        }

        [Test]
        public void EveryLevel_HasTheSameChunks()
        {
            RoadShape shape = TestRoads.Shape(Type, new Vec3(0, 0, 0), new Vec3(1000, 0, 0));
            var extras = new RoadExtras(
                new[] { new RoadGap(95, 320), new RoadGap(500, 520) }, Array.Empty<RoadMark>());
            double[][] starts = Enumerable.Range(0, 3).Select(level => RoadMeshBuilder
                .Build(shape, Type, NoRanges, MeshQuality.Realistic.AtLevel(level), extras).Chunks
                .Select(chunk => Math.Floor(chunk.StartDistance / MeshQuality.Realistic.ChunkLength)).ToArray()).ToArray();
            Assert.That(starts[1], Is.EqualTo(starts[0]));
            Assert.That(starts[2], Is.EqualTo(starts[0]));
        }

        private static RoadMesh Build(MeshQuality quality, params (double Start, double End)[] gaps) =>
            RoadMeshBuilder.Build(
                Straight, Type, NoRanges, quality, new RoadExtras(
                    gaps.Select(gap => new RoadGap(gap.Start, gap.End)).ToArray(), Array.Empty<RoadMark>()));

        private static double[] Along(RoadMesh mesh) => Points(mesh).Select(point => point.X).ToArray();

        private static IEnumerable<(double X, double Y, double Z)> Points(RoadMesh mesh)
        {
            foreach (float[] values in mesh.Chunks.SelectMany(chunk => chunk.Parts).Select(part => part.Positions))
            {
                for (int i = 0; i < values.Length; i += 3)
                {
                    yield return (values[i], values[i + 1], values[i + 2]);
                }
            }
        }

        /// <summary>道路に直角な三角形の数。</summary>
        private static int CapsAt(RoadMesh mesh, double distance) =>
            MeshAssert.Triangles(mesh).Count(t => t.Points.All(point => Math.Abs(point.X - distance) < 1e-3));
    }
}
