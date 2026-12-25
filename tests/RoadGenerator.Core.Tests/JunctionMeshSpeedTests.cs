using System;
using System.Diagnostics;
using System.Linq;
using NUnit.Framework;

namespace RoadGenerator.Core.Tests
{
    public class JunctionMeshSpeedTests : JunctionFixture
    {
        /// <summary>引いている間に毎回作り直すので、1コマに収まる速さがいる。</summary>
        [Test]
        public void FiveJunctions_AreFastEnough()
        {
            int main = Add(City, (0, 0, -500), (0, 0, 500));
            for (int i = 0; i < 5; i++)
            {
                Add(i % 2 == 0 ? Residential : Avenue, (-60, 0, 180 * i - 360), (60, 0, 180 * i - 360));
            }

            MeshQuality[] qualities =
            {
                MeshQuality.Realistic, MeshQuality.Realistic.AtLevel(1), MeshQuality.Realistic.AtLevel(2),
                MeshQuality.Collision,
            };
            double best = double.PositiveInfinity;
            for (int run = 0; run < 15; run++)
            {
                // 道路の形は、交差点がなくても計算するので、含めない。
                var index = new RoadIndex(Network, Types);
                foreach (Road road in Network.Roads)
                {
                    index.Shape(road.Id);
                }

                Stopwatch watch = Stopwatch.StartNew();
                foreach (Junction junction in index.JunctionsOf(main))
                {
                    foreach (MeshQuality quality in qualities)
                    {
                        JunctionMeshBuilder.Build(index, junction, quality);
                    }
                }

                best = Math.Min(best, watch.Elapsed.TotalMilliseconds);
                Assert.That(index.JunctionsOf(main), Has.Count.EqualTo(5));
            }

            TestContext.Out.WriteLine($"{best:F1} ms");
#if DEBUG
            Assert.That(best, Is.LessThan(100));
#else
            Assert.That(best, Is.LessThan(25));
#endif
        }
    }
}
