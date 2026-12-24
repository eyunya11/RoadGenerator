using System;
using System.Diagnostics;
using System.Linq;
using NUnit.Framework;

namespace RoadGenerator.Core.Tests
{
    public class RoadMeshSpeedTests
    {
        /// <summary>目標は50 ms。遅いCIでも落ちないように、上限は大きくしてある。</summary>
        [Test]
        public void OneKilometre_IsBuiltQuickly()
        {
            var network = new RoadNetwork();
            var types = new RoadTypeLibrary(StandardRoadTypes.All);
            Vec3[] points = Enumerable.Range(0, 12)
                .Select(i => new Vec3(i * 85, i % 3, i % 2 * 45)).ToArray();
            int id = new RoadNetworkEditor(network, types).AddRoad("city-two-lane", points).RoadId;
            Road road = network.FindRoad(id);

            double[] times = Enumerable.Range(0, 6).Select(_ => Measure()).Skip(1).OrderBy(t => t).ToArray();
            RoadMesh mesh = Build();
            TestContext.WriteLine(
                $"{RoadShapeBuilder.Build(network, road, types).Length:F0} m、角{road.Corners.Count}個、" +
                $"三角形{MeshAssert.TriangleCount(mesh)}個: {times[2]:F1} ms");

            Assert.That(times[2], Is.LessThan(500));

            RoadMesh Build() => RoadMeshBuilder.Build(
                RoadShapeBuilder.Build(network, road, types), types.Find(road.TypeId), road.Ranges,
                MeshQuality.Realistic);

            double Measure()
            {
                var watch = Stopwatch.StartNew();
                GC.KeepAlive(Build());
                return watch.Elapsed.TotalMilliseconds;
            }
        }
    }
}
