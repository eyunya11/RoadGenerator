using System;
using System.Linq;
using NUnit.Framework;

namespace RoadGenerator.Core.Tests
{
    public class RoadSlopeTests : TidyingFixture
    {
        [Test]
        public void Even_IsOneGrade()
        {
            int road = Add(City, (0, 0, 0), (60, 9, 0), (150, 6, 0));
            SetHeights(road, (100, 1));
            Slope(Whole(road), SlopeKind.Even);

            Assert.That(Road(road).Heights, Is.Empty);
            Assert.That(Shape(road).Heights.SteepestGrade, Is.EqualTo(0.04).Within(1e-9));
            Assert.That(Shape(road).Heights.KeyDistances, Is.Empty);
        }

        [Test]
        public void EaseEnds_ChoosesTheShortestLength()
        {
            int road = Add(City, (0, 0, 0), (150, 6, 0));
            Slope(Whole(road), SlopeKind.EaseEnds);

            AssertHeights(road, (17.5, 0), (132.5, 6));
            RoadShape shape = Shape(road);
            Assert.That(shape.PointAt(0).Grade, Is.Zero.Within(1e-9));
            Assert.That(shape.PointAt(150).Grade, Is.Zero.Within(1e-9));
            Assert.That(shape.PointAt(75).Position.Y, Is.EqualTo(3).Within(1e-9));
            Assert.That(shape.Heights.SteepestGrade, Is.EqualTo(6 / 115.0).Within(1e-9));
        }

        [Test]
        public void EaseEnds_GrowsWithTheGrade()
        {
            // 勾配が大きいほど、半径 450 m の丸みに長さが要る。
            int road = Add(City, (0, 0, 0), (200, 20, 0));
            Slope(Whole(road), SlopeKind.EaseEnds);
            double ease = Road(road).Heights.Min(height => height.Distance);
            double grade = 20 / (200 - 2 * ease);
            Assert.That(2 * ease, Is.EqualTo(450 * grade).Within(1e-3));
        }

        [TestCase(30, 30)]
        [TestCase(100, 37.5)]
        public void EaseEnds_UsesTheGivenLength(double length, double expected)
        {
            int road = Add(City, (0, 0, 0), (150, 6, 0));
            Slope(Whole(road), SlopeKind.EaseEnds, length);
            AssertHeights(road, (expected, 0), (150 - expected, 6));
        }

        [TestCase(4, 3.64)]
        [TestCase(-4, -3.64)]
        public void Hill_RaisesTheMiddle(double rise, double expected)
        {
            int road = Add(City, (0, 0, 0), (200, 0, 0));
            Slope(Whole(road), SlopeKind.Hill, 0, rise);
            Assert.That(Shape(road).PointAt(100).Position.Y, Is.EqualTo(expected).Within(1e-9));
        }

        [Test]
        public void MatchNeighbours_ContinuesBothGrades([Values] bool isReversed)
        {
            Add(Rural, (-100, -3, 0), (0, 0, 0));
            int road = isReversed ? Add(City, (150, 6, 0), (0, 0, 0)) : Add(City, (0, 0, 0), (150, 6, 0));
            Add(Rural, (250, 6, 0), (150, 6, 0));

            // 横へ出る道路の坂には合わせない。
            Add(Rural, (0, 0, 0), (0, 9, 100));
            Slope(Whole(road), SlopeKind.MatchNeighbours);

            RoadShape shape = Shape(road);
            Assert.That(shape.PointAt(isReversed ? 150 : 0).Grade, Is.EqualTo(isReversed ? -0.03 : 0.03).Within(1e-9));
            Assert.That(shape.PointAt(isReversed ? 0 : 150).Grade, Is.Zero.Within(1e-9));
        }

        [Test]
        public void MatchNeighbours_WithoutNeighbours_IsEven()
        {
            int road = Add(City, (0, 0, 0), (150, 6, 0));
            Slope(Whole(road), SlopeKind.MatchNeighbours);
            Assert.That(Road(road).Heights, Is.Empty);
        }

        [Test]
        public void MatchNeighbours_LooksAtTheSameRoadBeyondACorner()
        {
            int road = Add(City, (0, 0, 0), (100, 3, 0), (300, 3, 60), (400, 3, 0));
            Slope(Between(RoadPointId.Corner(road, 0), RoadPointId.Node(End(road).Id)), SlopeKind.MatchNeighbours);

            double corner = Shape(road).Plan.Corners[0].MiddleDistance;
            Assert.That(Shape(road).Heights.GradeAt(corner), Is.EqualTo(3 / corner).Within(1e-6));
        }

        [Test]
        public void Corners_KeepThePlan()
        {
            int road = Add(City, (0, 0, 0), (60, 9, 0), (60, 6, 60));
            RoadShape before = Shape(road);
            Slope(Whole(road), SlopeKind.EaseEnds);
            for (double s = 0; s <= before.Length; s += 1)
            {
                Vec2 gap = Shape(road).PointAt(s).Position.Plan - before.PointAt(s).Position.Plan;
                Assert.That(gap.Length, Is.LessThan(1e-9));
            }
        }

        [TestCase(SlopeKind.EaseEnds)]
        [TestCase(SlopeKind.Hill)]
        public void SeveralRoads_GiveTheSameSlopeAsOne(SlopeKind kind)
        {
            const string Avenue = "city-avenue";
            int one = Add(Avenue, (0, 0, 300), (240, 8, 300));

            // 継ぎ目の1つは、丸みの途中に来る。
            int a = Add(Avenue, (0, 0, 0), (20, 5, 0));
            int b = Add(Rural, (125, 1, 0), (20, 5, 0));
            int c = Add(Avenue, (125, 1, 0), (240, 8, 0));
            Editor.SetType(b, Avenue);
            Slope(Whole(one), kind, 0, 3);
            Slope(Whole(a, b, c), kind, 0, 3);

            for (double x = 0; x <= 240; x += 1)
            {
                double actual = x <= 20 ? HeightAt(a, x) : x <= 125 ? HeightAt(b, 125 - x) : HeightAt(c, x - 125);
                Assert.That(actual, Is.EqualTo(HeightAt(one, x)).Within(0.01), $"{x} m");
            }
        }

        [Test]
        public void OutsideOfThePath_StaysTheSame()
        {
            int road = Add(City, (0, 0, 0), (50, 1, 0), (100, 5, 30), (150, 3, 0), (200, 0, 50), (260, 0, 50));
            double length = Shape(road).Length;
            SetHeights(road, (10, 1), (length - 5, 2));
            RoadPath path = Between(RoadPointId.Corner(road, 0), RoadPointId.Corner(road, 2));
            Slope(path, SlopeKind.Hill, 0, 3);

            Assert.That(Road(road).Corners.Select(c => c.Position.Y).Where((_, i) => i != 1), Is.EqualTo(new[] { 1.0, 3, 0 }));
            double[] kept = Road(road).Heights.Select(h => h.Distance).OrderBy(d => d).ToArray();
            Assert.That(kept.First(), Is.EqualTo(10));
            Assert.That(kept.Last(), Is.EqualTo(length - 5));
        }

        [Test]
        public void Branch_FollowsTheSlope()
        {
            int road = Add(City, (0, 0, 0), (200, 0, 0));
            int branch = Add(Rural, (100, 0, 0), (100, 0, 60));
            Slope(Whole(road), SlopeKind.Hill, 0, 4);
            Assert.That(Start(branch).Position.Y, Is.EqualTo(3.64).Within(1e-9));
            AssertAttached(Start(branch));
        }

        [TestCase(SlopeKind.EaseEnds)]
        [TestCase(SlopeKind.Hill)]
        [TestCase(SlopeKind.MatchNeighbours)]
        public void Repeating_ChangesNothing_AndEvenRemovesTheHeights(SlopeKind kind)
        {
            Add(Rural, (-100, -3, 0), (0, 0, 0));
            int road = Add(City, (0, 0, 0), (80, 4, 50), (150, 6, 0));
            Slope(Whole(road), kind, 0, 3);
            string once = ToJson(Network);
            Slope(Whole(road), kind, 0, 3);
            Assert.That(ToJson(Network), Is.EqualTo(once));

            Slope(Whole(road), SlopeKind.Even);
            Assert.That(Road(road).Heights, Is.Empty);
        }

        /// <summary>坂を整えた道路のまっすぐな所をつかんで少し曲げても、坂に段ができない。</summary>
        [TestCase(SlopeKind.EaseEnds, 150, 6, 15)]
        [TestCase(SlopeKind.EaseEnds, 150, 6, 20)]
        [TestCase(SlopeKind.EaseEnds, 150, 6, 130)]
        [TestCase(SlopeKind.Hill, 200, 0, 95)]
        [TestCase(SlopeKind.Hill, 200, 0, 105)]
        public void Bending_KeepsTheSlopeSmooth(SlopeKind kind, double length, double height, double grabbed)
        {
            int road = Add(City, (0, 0, 0), (length, height, 0));
            Slope(Whole(road), kind, 0, 4);
            double before = Math.Abs(Shape(road).Heights.SteepestGrade);

            RoadGrip grip = RoadGripFinder.Find(new RoadIndex(Network, Types), new SnapQuery
            {
                Ray = new Ray3(new Vec3(grabbed, 50, 0), new Vec3(0, -1, 0)), Reach = 1,
            }, new RoadSelection());
            Assert.That(grip.Kind, Is.EqualTo(GripKind.Line));
            EditResult result = RoadEditing.Drag(
                Editor, grip, new RoadSelection(), grip.Position + new Vec3(0, 0, 3), false);

            Assert.That(result.Success, result.Error.ToString());
            Assert.That(Road(road).Corners, Has.Count.EqualTo(1));
            Assert.That(Math.Abs(Shape(road).Heights.SteepestGrade), Is.LessThan(before * 1.1));
        }

        /// <summary>区間の端の高さが、区間の坂で決まってしまうとき。</summary>
        [Test]
        public void EndOnThePathItself_IsRefused([Values] bool isOneRoad)
        {
            int first = isOneRoad
                ? Add("residential", (0, 0, 0), (100, 0, 0), (100, 0, 60), (50, 0, 60), (50, 0, 0))
                : Add("residential", (0, 0, 0), (100, 0, 0));
            int last = isOneRoad ? first : Add(City, (100, 0, 0), (100, 0, 60), (50, 0, 60), (50, 0, 0));
            Assert.That(End(last).OnRoadId, Is.EqualTo(first));

            RoadPath path = Whole(new[] { first, last }.Distinct().ToArray());
            AssertRefused(
                EditError.AttachedEnd,
                () => RoadTidying.Slope(Editor, path, new SlopePlan { Kind = SlopeKind.Even }));
            AssertRefused(EditError.AttachedEnd, () => RoadTidying.Straighten(Editor, path));

            Slope(Between(RoadPointId.Node(Start(first).Id), RoadPointId.Corner(last, 1)), SlopeKind.Hill, 0, 2);
        }

        [Test]
        public void BrokenNumbers_AreRefused()
        {
            int road = Add(City, (0, 0, 0), (200, 0, 0));
            RoadPath path = Whole(road);
            AssertRefused(EditError.NotFinite, () => RoadTidying.Slope(
                Editor, path, new SlopePlan { Kind = SlopeKind.Hill, Rise = double.NaN }));
            AssertRefused(EditError.NotFinite, () => RoadTidying.Slope(
                Editor, path, new SlopePlan { Kind = SlopeKind.EaseEnds, EaseLength = double.NaN }));
        }

        private double HeightAt(int road, double distance) => Shape(road).PointAt(distance).Position.Y;

        private void Slope(RoadPath path, SlopeKind kind, double ease = 0, double rise = 0)
        {
            EditResult result = RoadTidying.Slope(
                Editor, path, new SlopePlan { Kind = kind, EaseLength = ease, Rise = rise });
            Assert.That(result.Success, result.Error.ToString());
        }

        private void AssertHeights(int road, params (double Distance, double Height)[] expected)
        {
            RoadHeight[] heights = Road(road).Heights.OrderBy(height => height.Distance).ToArray();
            Assert.That(heights.Select(h => h.Distance), Is.EqualTo(expected.Select(e => e.Distance)).Within(1e-6));
            Assert.That(heights.Select(h => h.Height), Is.EqualTo(expected.Select(e => e.Height)).Within(1e-6));
        }
    }
}
