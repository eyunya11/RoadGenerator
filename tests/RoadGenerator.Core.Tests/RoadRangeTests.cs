using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace RoadGenerator.Core.Tests
{
    public class RoadRangeTests
    {
        // 左の縁石の、車道側と歩道側の端。
        private const double KerbRoadSide = 3.5;
        private const double KerbWalkSide = 3.65;

        [Test]
        public void NoSidewalk_RemovesTheSidewalkAndKerb()
        {
            RoadMesh mesh = Build(Range(RangeKind.NoSidewalk, 20, 40, RoadSide.Left));

            Assert.That(
                MeshAssert.TopArea(mesh, SurfaceKind.Kerb, SurfaceKind.Sidewalk), Is.EqualTo(360).Within(0.01));
            Assert.That(
                MeshAssert.TopArea(Build(Range(RangeKind.NoSidewalk, 20, 40)), SurfaceKind.Kerb, SurfaceKind.Sidewalk),
                Is.EqualTo(320).Within(0.01));
        }

        [Test]
        public void NoKerb_LowersTheKerbGradually()
        {
            RoadMesh mesh = Build(Range(RangeKind.NoKerb, 20, 40, RoadSide.Left));

            Assert.That(HeightAt(mesh, 19, KerbRoadSide), Is.EqualTo(0.15).Within(1e-3));
            Assert.That(HeightAt(mesh, 20.5, KerbRoadSide), Is.EqualTo(0.075).Within(1e-3));
            Assert.That(HeightAt(mesh, 30, KerbRoadSide), Is.EqualTo(0).Within(1e-3));
            Assert.That(HeightAt(mesh, 39.5, KerbRoadSide), Is.EqualTo(0.075).Within(1e-3));
            Assert.That(HeightAt(mesh, 30, KerbWalkSide), Is.EqualTo(0.05).Within(1e-3));
            Assert.That(HeightAt(mesh, 30, -KerbRoadSide), Is.EqualTo(0.15).Within(1e-3));
            Assert.That(MeshAssert.TopArea(mesh, SurfaceKind.Kerb), Is.EqualTo(0.15 * (100 + 82)).Within(0.01));
        }

        [Test]
        public void ShortNoKerb_TurnsBackInTheMiddle()
        {
            RoadMesh mesh = Build(Range(RangeKind.NoKerb, 20, 21, RoadSide.Left));

            Assert.That(HeightAt(mesh, 20.5, KerbRoadSide), Is.EqualTo(0.075).Within(1e-3));
        }

        [Test]
        public void NoKerb_StaysLowAtTheRoadEnds()
        {
            RoadMesh mesh = Build(Range(RangeKind.NoKerb, 0, 100));

            Assert.That(HeightAt(mesh, 0.01, KerbRoadSide), Is.EqualTo(0).Within(1e-3));
            Assert.That(HeightAt(mesh, 99.99, -KerbRoadSide), Is.EqualTo(0).Within(1e-3));
        }

        [Test]
        public void TouchingNoKerbRanges_AreJoined()
        {
            RoadMesh mesh = Build(
                Range(RangeKind.NoKerb, 30, 40), Range(RangeKind.NoKerb, 20, 30), Range(RangeKind.NoKerb, 35, 50));

            Assert.That(HeightAt(mesh, 30, KerbRoadSide), Is.EqualTo(0).Within(1e-3));
            Assert.That(HeightAt(mesh, 40, KerbRoadSide), Is.EqualTo(0).Within(1e-3));
        }

        [Test]
        public void CenterLine_ChangesStyleAndColor()
        {
            RoadMesh mesh = Build(Line(RangeKind.CenterLine, 20, 60, LineStyle.Solid, LineColor.Orange));

            Assert.That(MeshAssert.TopArea(mesh, SurfaceKind.OrangeLine), Is.EqualTo(6).Within(0.01));
            Assert.That(MeshAssert.TopArea(mesh, SurfaceKind.WhiteLine), Is.EqualTo(34.5).Within(0.01));
        }

        [Test]
        public void LaterRange_WinsWhereTheyOverlap()
        {
            RoadMesh mesh = Build(
                Line(RangeKind.CenterLine, 20, 60, LineStyle.Solid, LineColor.Orange),
                Line(RangeKind.CenterLine, 40, 80, LineStyle.None, LineColor.White));

            Assert.That(MeshAssert.TopArea(mesh, SurfaceKind.OrangeLine), Is.EqualTo(3).Within(0.01));
        }

        [Test]
        public void OuterLine_ChangesOnlyTheChosenSide()
        {
            RoadRange range = Line(RangeKind.OuterLine, 0, 100, LineStyle.None, LineColor.White);
            range.Side = RoadSide.Left;

            Assert.That(MeshAssert.TopArea(Build(range), SurfaceKind.WhiteLine), Is.EqualTo(22.5).Within(0.01));
        }

        /// <summary>中央分離帯の両脇に路肩があると、外側線は片側に2本ある。</summary>
        [Test]
        public void OuterLine_StaysOnItsSideOfTheMedian()
        {
            RoadType type = TestRoads.Type("city-avenue");
            int median = type.Ground.Bands.FindIndex(band => band.Kind == BandKind.Median);
            type.Ground.Bands.Insert(median + 1, new SectionBand { Kind = BandKind.Shoulder, Width = 0.5 });
            type.Ground.Bands.Insert(median, new SectionBand { Kind = BandKind.Shoulder, Width = 0.5 });
            RoadRange range = Line(RangeKind.OuterLine, 0, 100, LineStyle.None, LineColor.White);
            range.Side = RoadSide.Left;

            RoadRange[] ranges = { range, Line(RangeKind.LaneLine, 0, 100, LineStyle.None, LineColor.White) };
            RoadMesh mesh = RoadMeshBuilder.Build(TestRoads.Straight(type), type, ranges, MeshQuality.Simple);

            Assert.That(MeshAssert.TopArea(mesh, SurfaceKind.WhiteLine), Is.EqualTo(30).Within(0.01), "2本が残る");
            Assert.That(
                MeshAssert.Triangles(mesh).Where(t => t.Surface == SurfaceKind.WhiteLine).SelectMany(t => t.Points).Select(point => point.Z),
                Is.All.LessThan(0), "残るのは右の車道の線");
        }

        [Test]
        public void LaneLine_ChangesTheLinesBetweenLanes()
        {
            RoadType type = TestRoads.Type("city-avenue");
            RoadRange[] ranges = { Line(RangeKind.LaneLine, 0, 100, LineStyle.Solid, LineColor.White) };
            RoadMesh mesh = RoadMeshBuilder.Build(TestRoads.Straight(type), type, ranges, MeshQuality.Simple);

            Assert.That(MeshAssert.TopArea(mesh, SurfaceKind.WhiteLine), Is.EqualTo(60).Within(0.01));
        }

        [Test]
        public void Form_UsesTheOtherSection()
        {
            RoadType type = TestRoads.Type("city-two-lane");
            type.HasBridge = true;
            type.Bridge = TestRoads.Type("rural-two-lane").Ground;
            RoadRange[] ranges = { new RoadRange { Kind = RangeKind.Form, Start = 20, End = 40, Form = RoadForm.Bridge } };
            RoadShape shape = TestRoads.Straight(type);
            RoadMesh mesh = RoadMeshBuilder.Build(shape, type, ranges, MeshQuality.Simple);

            Assert.That(MeshAssert.TopArea(mesh), Is.EqualTo(80 * 11 + 20 * 7).Within(0.01));
            MeshAssert.IsValid(mesh);
            MeshAssert.IsClosed(mesh, shape);
        }

        [TestCase(RangeKind.NoSidewalk)]
        [TestCase(RangeKind.NoKerb)]
        [TestCase(RangeKind.CenterLine)]
        public void RangeBeyondTheRoad_IsCutAtTheEnds(RangeKind kind)
        {
            Assert.That(
                MeshAssert.Values(Build(Line(kind, -10, 500, LineStyle.Solid, LineColor.Orange))),
                Is.EqualTo(MeshAssert.Values(Build(Line(kind, 0, 100, LineStyle.Solid, LineColor.Orange)))));
        }

        [TestCase(50, 50)]
        [TestCase(60, 40)]
        [TestCase(150, 200)]
        [TestCase(double.NaN, 40)]
        public void EmptyRange_ChangesNothing(double start, double end)
        {
            Assert.That(
                MeshAssert.Values(Build(Range(RangeKind.NoSidewalk, start, end))),
                Is.EqualTo(MeshAssert.Values(Build())));
        }

        private static IEnumerable<TestCaseData> Combinations()
        {
            yield return Case("歩道なし", Range(RangeKind.NoSidewalk, 20, 40, RoadSide.Left));
            yield return Case("縁石なし", Range(RangeKind.NoKerb, 20, 40, RoadSide.Left));
            yield return Case("短い縁石なし", Range(RangeKind.NoKerb, 20, 21));
            yield return Case(
                "重なり",
                Line(RangeKind.CenterLine, 20, 60, LineStyle.Solid, LineColor.Orange),
                Line(RangeKind.CenterLine, 40, 80, LineStyle.None, LineColor.White),
                Range(RangeKind.NoKerb, 95, 130, RoadSide.Left),
                Range(RangeKind.NoSidewalk, 99.5, 160, RoadSide.Right),
                Range(RangeKind.NoSidewalk, 120, 160, RoadSide.Left));

            TestCaseData Case(string name, params RoadRange[] ranges) =>
                new TestCaseData((object)ranges).SetName(name);
        }

        [TestCaseSource(nameof(Combinations))]
        public void Combinations_AreClosedAndFaceUp(RoadRange[] ranges)
        {
            RoadType type = TestRoads.Type("city-two-lane");
            foreach (RoadShape shape in new[] { TestRoads.Straight(type), TestRoads.Winding(type) })
            {
                foreach (MeshQuality quality in new[] { MeshQuality.Realistic, MeshQuality.Simple, MeshQuality.Collision })
                {
                    RoadMesh mesh = RoadMeshBuilder.Build(shape, type, ranges, quality);

                    MeshAssert.IsValid(mesh);
                    MeshAssert.IsClosed(mesh, shape);
                }
            }
        }

        [Test]
        public void OwnSections_StayClosedAndFaceUp()
        {
            var random = new Random(5);
            for (int i = 0; i < 300; i++)
            {
                RoadType type = TestRoads.Type("city-two-lane");
                type.Ground = new RoadSection { Bands = Bands(random).ToList() };
                double start = Pick(random, 0, 60);
                RoadRange range = Range(
                    random.Next(3) > 0 ? RangeKind.NoKerb : RangeKind.NoSidewalk,
                    start, start + Pick(random, 1, 40), (RoadSide)random.Next(3));
                RoadShape shape = random.Next(2) == 0 ? TestRoads.Straight(type) : TestRoads.Winding(type);

                RoadMesh mesh = RoadMeshBuilder.Build(shape, type, new[] { range }, MeshQuality.Realistic);

                MeshAssert.IsValid(mesh);
                MeshAssert.IsClosed(mesh, shape, 0.09);
            }
        }

        [Test]
        public void LoweredKerb_FacesTheRoad()
        {
            RoadType type = TestRoads.Type("city-two-lane");
            type.Ground = new RoadSection { Bands = { Band(BandKind.Lane, 3.65), Band(BandKind.Sidewalk, 3.8) } };

            MeshAssert.IsValid(RoadMeshBuilder.Build(
                TestRoads.Straight(type), type,
                new[] { Range(RangeKind.NoKerb, 27.18, 33.95, RoadSide.Right) }, MeshQuality.Realistic));
        }

        private static RoadMesh Build(params RoadRange[] ranges)
        {
            RoadType type = TestRoads.Type("city-two-lane");
            return RoadMeshBuilder.Build(TestRoads.Straight(type), type, ranges, MeshQuality.Simple);
        }

        /// <summary>歩道、側溝、路肩、車線、中央分離帯を、よくある順に並べる。</summary>
        private static IEnumerable<SectionBand> Bands(Random random)
        {
            foreach (SectionBand band in Side())
            {
                yield return band;
            }

            int lanes = random.Next(1, 5);
            for (int i = 0; i < lanes; i++)
            {
                yield return Band(BandKind.Lane, Pick(random, 2, 4));
                if (i == 1 && lanes > 2 && random.Next(2) == 0)
                {
                    yield return Band(BandKind.Median, Pick(random, 0.5, 3));
                }
            }

            foreach (SectionBand band in Side().Reverse())
            {
                yield return band;
            }

            SectionBand[] Side() => new[]
            {
                Band(BandKind.Sidewalk, Pick(random, 0.5, 4)), Band(BandKind.Gutter, Pick(random, 0.3, 1)),
                Band(BandKind.Shoulder, Pick(random, 0.3, 3)),
            }.Where(band => random.Next(2) == 0).ToArray();
        }

        private static double Pick(Random random, double least, double most) =>
            Math.Round(least + random.NextDouble() * (most - least), 2);

        private static SectionBand Band(BandKind kind, double width) => new SectionBand { Kind = kind, Width = width };

        private static RoadRange Range(RangeKind kind, double start, double end, RoadSide side = RoadSide.Both) =>
            new RoadRange { Kind = kind, Start = start, End = end, Side = side };

        private static RoadRange Line(RangeKind kind, double start, double end, LineStyle style, LineColor color) =>
            new RoadRange { Kind = kind, Start = start, End = end, Style = style, Color = color };

        /// <summary>まっすぐな道路の、縁石の幅の中での面の高さ。</summary>
        private static double HeightAt(RoadMesh mesh, double distance, double offset)
        {
            // 境目ちょうどでは2つの面に当たるので、縁石の内側へ少しずらす。
            double sign = Math.Sign(offset);
            double size = Math.Abs(offset);
            var point = new Vec2(distance, sign * (size < 3.6 ? size + 1e-4 : size - 1e-4));
            foreach (MeshAssert.Triangle t in MeshAssert.Triangles(mesh).Where(t => t.Normal.Y > 1e-9))
            {
                double[] weights = Enumerable.Range(0, 3).Select(i => Vec2.Cross(
                    t.Points[(i + 2) % 3].Plan - t.Points[(i + 1) % 3].Plan,
                    point - t.Points[(i + 1) % 3].Plan) / -t.Normal.Y).ToArray();
                if (weights.All(w => w >= -1e-9))
                {
                    return weights.Select((w, i) => w * t.Points[i].Y).Sum();
                }
            }

            throw new InvalidOperationException($"{distance} m に面がない");
        }
    }
}
