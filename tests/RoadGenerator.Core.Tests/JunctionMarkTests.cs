using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace RoadGenerator.Core.Tests
{
    /// <summary>交差点の中の、横断歩道、停止線、車線の線、縁石の切り下げ。北（+Z）へ進む道路の左は西（-X）。</summary>
    public class JunctionMarkTests : JunctionFixture
    {
        private RoadMesh _mesh;
        private MeshAssert.Triangle[] _white;

        [Test]
        public void CityCross_HasFourCrosswalksAndStopLines()
        {
            AddThrough(City, 0);
            AddThrough(City, 90);
            Build();

            // 縞は中央から0.90ごと。角の途中を渡るので、車道の幅より外にも1本ずつ入る。縁石との間は0.9 m未満。
            foreach (double z in new[] { 6.6, 8.5, 10.4 })
            {
                Assert.That(
                    Enumerable.Range(-8, 17).Where(i => IsWhite(i * 0.45, z)).Select(i => i * 0.45),
                    Is.EqualTo(new[] { -3.6, -2.7, -1.8, -0.9, 0, 0.9, 1.8, 2.7, 3.6 }).Within(1e-9), $"{z}");
            }

            Assert.That(new[] { 6.4, 10.6 }.Any(z => IsWhite(0, z)), Is.False);

            // 北の口へ入る車は南へ進むので、車線は東側。
            Assert.That(IsWhite(0.2, 12.7) && IsWhite(2.8, 12.7));
            Assert.That(IsWhite(-0.2, 12.7) || IsWhite(-2.8, 12.7), Is.False);
            Assert.That(IsWhite(1.5, 12.45) || IsWhite(1.5, 13.0), Is.False);
            Assert.That(IsWhite(-1.5, -12.7) && !IsWhite(1.5, -12.7));
            Assert.That(IsWhite(12.7, -1.5) && !IsWhite(12.7, 1.5));
            Assert.That(IsWhite(-12.7, 1.5) && !IsWhite(-12.7, -1.5));

            // 停止線の手前には、中央線と外側線が口まで続く。中には何もない。
            Assert.That(IsWhite(0, 13.0) && IsWhite(0, 13.2) && IsWhite(3, 13.1) && IsWhite(-3, 13.1));
            Assert.That(
                _white.Where(t => t.Points.All(p => Math.Abs(p.X) < 6.4 && Math.Abs(p.Z) < 6.4)), Is.Empty);
            Assert.That(IsWhite(3, 11.5) || IsWhite(0, 11.5), Is.False);

            // 縞7本と、角で欠ける2本、停止線、線の残りが、4つの口に。
            double rest = 4 * (3 * 0.45 + 2 * 0.15 * 0.3) + 2 * 0.15 * 0.3;
            Assert.That(
                MeshAssert.TopArea(_mesh, SurfaceKind.WhiteLine),
                Is.InRange(4 * 8 * 0.45 * 4 + rest, 4 * 9 * 0.45 * 4 + rest));
        }

        [TestCase(90, false)]
        [TestCase(-90, true)]
        public void MainRoad_KeepsItsLines(double side, bool isEast)
        {
            AddThrough(Avenue, 0);
            AddFrom(Residential, side);
            Build();

            // 車線の線は、道路の始点から10 mごと。
            for (double z = -5.75; z < 6; z += 0.5)
            {
                bool isPainted = (z + 100) % 10 < 5;
                Assert.That(IsWhite(4, z), Is.EqualTo(isPainted), $"{z}");
                Assert.That(IsWhite(-4, z), Is.EqualTo(isPainted), $"{z}");
                Assert.That(IsWhite(7.25, z), Is.EqualTo(isEast), $"{z}");
                Assert.That(IsWhite(-7.25, z), Is.EqualTo(!isEast), $"{z}");
            }

            Assert.That(Heights(SurfaceKind.Median).Any());
        }

        [Test]
        public void CrossedMainRoad_LosesBothOuterLines()
        {
            AddThrough(Avenue, 0);
            AddThrough(Residential, 90);
            Build();
            Assert.That(IsWhite(4, 2) && IsWhite(-4, 2));
            Assert.That(IsWhite(7.25, 0) || IsWhite(-7.25, 0), Is.False);

            // 住宅街の停止線は、入る車から見て左の半分だけ。
            Assert.That(IsWhite(9.9, -1) && !IsWhite(9.9, 1));
            Assert.That(IsWhite(-9.9, 1) && !IsWhite(-9.9, -1));
        }

        [Test]
        public void Crosswalks_ReachTheKerb_WithoutTouchingEachOther(
            [Values(City, Avenue)] string second, [Values(35, 45, 60, 75, 90, 130)] double degrees)
        {
            AddThrough(City, 0);
            AddThrough(second, degrees);
            Junction junction = Build();
            var bars = new List<(int Mouth, RoadMark Mark)>();
            foreach (RoadMark mark in JunctionMarks.Create(junction, MeshQuality.Realistic)
                .Where(mark => Math.Abs((mark.Corners[0] - mark.Corners[1]).Length - 0.45) < 1e-3
                    && Math.Abs((mark.Corners[0] - mark.Corners[3]).Length - 4) < 0.2))
            {
                Vec2 middle = (mark.Corners[0] + mark.Corners[2]) * 0.5;
                int nearest = Enumerable.Range(0, junction.Mouths.Count).OrderBy(i =>
                {
                    JunctionMouth mouth = junction.Mouths[i];
                    PlanPoint point = Index.Shape(mouth.RoadId).Plan.PointAt(
                        mouth.Layout.CrosswalkStartAt(0) + (mouth.LeavesForward ? 2 : -2));
                    return (point.Position - middle).Length;
                }).First();
                bars.Add((nearest, mark));
            }

            foreach (IGrouping<int, (int Mouth, RoadMark Mark)> group in bars.GroupBy(bar => bar.Mouth))
            {
                Road road = Road(junction.Mouths[group.Key].RoadId);
                Assert.That(group.Count(), Is.InRange(7, road.TypeId == City ? 17 : 25), $"{group.Key}");
            }

            Assert.That(bars.Select(bar => bar.Mouth).Distinct().Count(), Is.EqualTo(4));

            // 同じ場所に、2つの口の縞が引かれていない。
            double sum = 0;
            for (double x = -40; x < 40; x += 0.2)
            {
                for (double z = -40; z < 40; z += 0.2)
                {
                    var point = new Vec2(x, z);
                    sum += bars.Where(bar => Holds(bar.Mark, point)).Select(bar => bar.Mouth).Distinct().Count() > 1
                        ? 0.04 : 0;
                }
            }

            Assert.That(sum, Is.LessThan(0.3));
        }

        private static bool Holds(RoadMark mark, Vec2 point)
        {
            if ((mark.Corners[0] - point).Length > 6)
            {
                return false;
            }

            double[] turns = Enumerable.Range(0, 4)
                .Select(i => Vec2.Cross(mark.Corners[(i + 1) % 4] - mark.Corners[i], point - mark.Corners[i])).ToArray();
            return turns.All(turn => turn > 0) || turns.All(turn => turn < 0);
        }

        [Test]
        public void SmallRoads_HaveNoMarks()
        {
            AddThrough(Residential, 0);
            AddThrough(Residential, 90);
            Build();
            Assert.That(_white, Is.Empty);
        }

        [Test]
        public void FiveEnds_HaveFiveCrosswalks()
        {
            AddEnds((City, 0), (City, 72), (City, 144), (City, 216), (City, 288));
            Junction junction = Build();
            Assert.That(junction.Control, Is.EqualTo(JunctionControl.Signal));
            foreach (JunctionMouth mouth in junction.Mouths)
            {
                PlanPoint point = Index.Shape(mouth.RoadId).Plan.PointAt(
                    mouth.Layout.CrosswalkStartAt(0) + (mouth.LeavesForward ? 2 : -2));
                Assert.That(new[] { -2.7, 0, 2.7 }.All(left => IsWhite(point.Offset(left).X, point.Offset(left).Z)));
                Assert.That(IsWhite(point.Offset(0.45).X, point.Offset(0.45).Z), Is.False);
            }
        }

        [TestCase(City, 180, true)]
        [TestCase(City, 170, true)]
        [TestCase(Rural, 180, false)]
        public void EndsInARow_ShareTheirLines_OnlyWhenTheSame(string second, double degrees, bool isThrough)
        {
            AddEnds((City, 0), (second, degrees), (Residential, 90));
            Junction junction = Build();
            Assert.That(junction.Control, Is.EqualTo(JunctionControl.Stop));

            // どちらの道路も原点から始まるので、北側は0〜5 mが塗られる。
            Assert.That(IsWhite(0, 4), Is.EqualTo(isThrough));
            Assert.That(IsWhite(-3, 0.5) || IsWhite(-3.05, 0.5) || IsWhite(-2.95, 0.5), Is.EqualTo(isThrough));
            Assert.That(IsWhite(3, 0.5), Is.False);
        }

        [TestCase(1.15, true)]
        [TestCase(0.65, false)]
        public void ShortDash_IsNotDrawn(double length, bool isDrawn)
        {
            // 停止線の外側（12.95）から破線の終わり（始点から115 m）までが、この長さになる。
            Add(City, (0, 0, 12.95 + length - 115), (0, 0, 100));
            AddThrough(City, 90);
            Build();
            Assert.That(IsWhite(0, 13.1), Is.EqualTo(isDrawn));
        }

        [Test]
        public void Kerb_IsLowBesideTheCrosswalk()
        {
            AddThrough(City, 0);
            AddThrough(City, 90);
            Build();
            (double Along, double Height)[] kerbs = KerbHeights().ToArray();
            Assert.That(kerbs.Count(kerb => kerb.Along >= 6.499 && kerb.Along <= 10.501), Is.GreaterThan(8));
            foreach ((double along, double height) in kerbs)
            {
                double expected = along >= 6.499 && along <= 10.501 ? 0.02
                    : along < 6.5 ? 0.02 + 0.13 * Math.Min(1, 6.5 - along) : 0.02 + 0.13 * Math.Min(1, along - 10.5);
                Assert.That(height, Is.EqualTo(expected).Within(0.004), $"{along}");
            }

            // 歩道の面は、縁石のすぐ後ろで5 cmのまま続く。
            Assert.That(Heights(SurfaceKind.Sidewalk).Max() - Heights(SurfaceKind.Sidewalk).Min(), Is.LessThan(0.02));
        }

        [Test]
        public void Kerb_StaysWithoutACrosswalk()
        {
            int first = AddThrough(City, 0);
            int second = AddThrough(City, 90);
            int place = Network.Crossings.Single().Id;
            Editor.SetMouths((
                from road in new[] { first, second }
                from forward in new[] { true, false }
                select (place, new MouthEdit { RoadId = road, LeavesForward = forward, Crosswalk = EquipmentChoice.Off }))
                .ToArray());
            Build();
            Assert.That(KerbHeights().Select(kerb => kerb.Height), Is.All.EqualTo(0.15).Within(1e-3));
        }

        [Test]
        public void ManualCrosswalk_CutsTheMedian([Values(90, 65)] double degrees)
        {
            int avenue = AddThrough(Avenue, 0);
            AddThrough(Residential, degrees);
            Editor.SetMouths(new[]
            {
                (Network.Crossings.Single().Id,
                    new MouthEdit { RoadId = avenue, LeavesForward = true, Crosswalk = EquipmentChoice.On }),
            });
            Junction junction = Build();
            Assert.That(junction.Control, Is.EqualTo(JunctionControl.Stop));
            MouthLayout layout = junction.Mouths.Single(m => m.RoadId == avenue && m.LeavesForward).Layout;
            double start = Math.Min(layout.CrosswalkStartAt(0.75), layout.CrosswalkStartAt(-0.75)) - 100;
            double end = Math.Max(layout.CrosswalkStartAt(0.75), layout.CrosswalkStartAt(-0.75)) - 96;

            Vec3[] median = MeshAssert.Triangles(_mesh).Where(t => t.Surface == SurfaceKind.Median)
                .SelectMany(t => t.Points).ToArray();
            Assert.That(median.Where(p => p.Z > start + 1e-3 && p.Z < end - 1e-3), Is.Empty);
            Assert.That(median.Any(p => Math.Abs(p.Z - start) < 1e-3) && median.Any(p => Math.Abs(p.Z - end) < 1e-3));
            Assert.That(IsWhite(0, (start + end) / 2));

            // 切り口をふさぐ面。
            foreach (double z in new[] { start, end })
            {
                Assert.That(MeshAssert.Triangles(_mesh).Any(t =>
                    t.Surface == SurfaceKind.Side && t.Points.All(p => Math.Abs(p.Z - z) < 1e-3 && Math.Abs(p.X) < 0.76)));
            }

            // 横断歩道から停止線の場所までは、車線の線を消す。その先は続く。
            Assert.That(IsWhite(4, (start + end) / 2) && !IsWhite(4.05, end + 1), Is.False);
        }

        [Test]
        public void Marks_FollowTheQuality()
        {
            AddThrough(City, 0);
            AddThrough(City, 90);
            Junction junction = Build(MeshQuality.Collision);
            Assert.That(_white, Is.Empty);
            Assert.That(JunctionMarks.Create(junction, MeshQuality.Collision), Is.Empty);
            Assert.That(KerbHeights().Min(kerb => kerb.Height), Is.EqualTo(0.02).Within(1e-3));

            Build(MeshQuality.Realistic.AtLevel(2));
            Assert.That(IsWhite(0, 8.5) && IsWhite(1.5, 12.7) && !IsWhite(0, 13.1));
        }

        [Test]
        public void Marks_AreInTheWorld()
        {
            Add(City, (500, 3, 200), (500, 3, 400));
            Add(City, (400, 3, 300), (600, 3, 300));
            foreach (RoadMark mark in JunctionMarks.Create(FindOne(), MeshQuality.Realistic))
            {
                Assert.That(mark.Corners.All(corner => (corner - new Vec2(500, 300)).Length < 20));
            }
        }

        /// <summary>原点の交差点を張り、白の三角形を集める。</summary>
        private Junction Build(MeshQuality quality = null)
        {
            Junction junction = FindOne();
            _mesh = JunctionMeshBuilder.Build(Index, junction, quality ?? MeshQuality.Realistic);
            _white = MeshAssert.Triangles(_mesh).Where(t => t.Surface == SurfaceKind.WhiteLine).ToArray();
            return junction;
        }

        private bool IsWhite(double x, double z) => _white.Any(triangle => Enumerable.Range(0, 3).All(i =>
            Vec2.Cross(
                (triangle.Points[(i + 1) % 3] - triangle.Points[i]).Plan,
                new Vec2(x, z) - triangle.Points[i].Plan) <= 0));

        private double[] Heights(SurfaceKind surface) =>
            MeshAssert.Triangles(_mesh).Where(t => t.Surface == surface).SelectMany(t => t.Points)
                .Select(point => point.Y).ToArray();

        /// <summary>縁石の車道側の、近いほうの道路に沿った場所と、車道からの高さ。</summary>
        private IEnumerable<(double Along, double Height)> KerbHeights() =>
            from point in MeshAssert.Triangles(_mesh).Where(t => t.Surface == SurfaceKind.Kerb).SelectMany(t => t.Points)
            group point.Y by (Math.Round(point.X, 3), Math.Round(point.Z, 3)) into heights
            let along = Math.Max(Math.Abs(heights.Key.Item1), Math.Abs(heights.Key.Item2))
            let height = heights.Max() - heights.Min()
            where height > 1e-3
            where IsRoadSide(heights.Key.Item1, heights.Key.Item2)
            select (along, height);

        private bool IsRoadSide(double x, double z) => MeshAssert.Triangles(_mesh)
            .Where(t => t.Surface == SurfaceKind.Asphalt || t.Surface == SurfaceKind.WhiteLine).SelectMany(t => t.Points)
            .Any(point => Math.Abs(point.X - x) < 2e-3 && Math.Abs(point.Z - z) < 2e-3);
    }
}
