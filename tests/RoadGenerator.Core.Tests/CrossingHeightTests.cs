using System;
using System.Linq;
using NUnit.Framework;

namespace RoadGenerator.Core.Tests
{
    public class CrossingHeightTests : NetworkFixture
    {
        private const string Avenue = "city-avenue";
        private const string Residential = "residential";

        [Test]
        public void SmallerRoad_MeetsTheAvenue_AndReturns()
        {
            int avenue = Add(Avenue, (0, 0, -100), (0, 0, 100));
            int road = Add(City, (-100, 0.8, 0), (100, 0.8, 0));

            Assert.That(HeightAt(road, 100), Is.EqualTo(0).Within(1e-3));
            Assert.That(HeightAt(road, 40), Is.EqualTo(0.8).Within(1e-3));
            Assert.That(HeightAt(road, 160), Is.EqualTo(0.8).Within(1e-3));
            Assert.That(Math.Abs(Shape(road).Heights.SteepestGrade), Is.LessThanOrEqualTo(0.026));
            Assert.That(Enumerable.Range(0, 201).Select(d => HeightAt(avenue, d)), Is.All.EqualTo(0));

            Editor.SetCrossingIgnored(Network.Crossings.Single().Id, true);
            Assert.That(HeightAt(road, 100), Is.EqualTo(0.8).Within(1e-9));
        }

        [Test]
        public void FlatOnOneSide_StillMeetsExactly()
        {
            Add(City, (0, 0, -100), (0, 0, 100));
            int road = Add(City, (-100, 0, 0), (100, 0.9, 0));
            SetHeights(road, (100, 0.0), (104, 0.6));
            Assert.That(HeightAt(road, 100), Is.EqualTo(0).Within(1e-3));
        }

        [Test]
        public void SameWidth_EarlierRoadIsMain_UntilAWiderOneIsDrawn()
        {
            int first = Add(City, (0, 0, -100), (0, 0, 100));
            int second = Add(City, (-100, 0.5, 0), (100, 0.5, 0));
            Assert.That(HeightAt(first, 100), Is.EqualTo(0).Within(1e-3));
            Assert.That(HeightAt(second, 100), Is.EqualTo(0).Within(1e-3));

            Use(Network);
            int avenue = Add(Avenue, (-100, 0.6, 60), (100, 0.6, 60));
            Assert.That(HeightAt(avenue, 100), Is.EqualTo(0.6).Within(1e-9));
            Assert.That(HeightAt(first, 160), Is.EqualTo(0.6).Within(1e-3));
            Assert.That(Editor.ChangedRoadIds, Is.SupersetOf(new[] { first, avenue }));
        }

        [Test]
        public void NearbyCornerAndEnd_KeepTheirHeights()
        {
            Add(Avenue, (0, 0, -100), (0, 0, 100));
            int road = Add(City, (-20, 0.8, 0), (30, 0.8, 0), (30, 0.8, 100));
            RoadShape shape = Shape(road);
            Assert.That(HeightAt(road, 0), Is.EqualTo(0.8).Within(1e-9));
            Assert.That(HeightAt(road, 20), Is.EqualTo(0).Within(1e-3));
            // 角のすぐ先は、角の高さのまま続く。
            Assert.That(HeightAt(road, shape.Plan.Corners[0].MiddleDistance + 20), Is.EqualTo(0.8).Within(1e-3));
        }

        [Test]
        public void SlopingMain_GivesItsHeightThere()
        {
            int main = Add(Avenue, (0, 0, -100), (0, 10, 100));
            int road = Add(City, (-100, 5.5, 20), (100, 5.5, 20));
            double height = HeightAt(main, 120);

            Assert.That(height, Is.EqualTo(6).Within(0.01));
            Assert.That(HeightAt(road, 100), Is.EqualTo(height).Within(1e-3));
            Assert.That(Shape(road).Heights.GradeAt(100), Is.EqualTo(0).Within(1e-6));
        }

        [Test]
        public void SideRoad_FollowsTheMatchedHeight()
        {
            Add(Avenue, (0, 0, -100), (0, 0, 100));
            int road = Add(City, (-100, 0.8, 0), (100, 0.8, 0));
            int side = Add(Rural, (15, HeightAt(road, 115), 0), (15, 0.8, 80));
            AssertAttached(Start(side));

            Editor.SetCrossingIgnored(Network.Crossings.Single().Id, true);
            AssertAttached(Start(side));
            Assert.That(Start(side).Position.Y, Is.EqualTo(0.8).Within(1e-3));

            Use(Network);
            Editor.SetCrossingIgnored(Network.Crossings.Single().Id, false);
            AssertAttached(Start(side));
            Assert.That(Editor.ChangedRoadIds, Does.Contain(side));
        }

        [Test]
        public void ThreeRoadsInARing_Settle()
        {
            int a = Add(City, (-100, 0, 0), (100, 0, 0));
            int b = Add(City, (-60, 0.4, -40), (60, 0.4, 100));
            int c = Add(City, (60, 0.8, -40), (-60, 0.8, 100));
            Assert.That(Network.Crossings, Has.Count.EqualTo(3));
            Assert.That(Network.Crossings.All(crossing => crossing.IsJunction));
            AssertMatched();

            string before = ToJson(Network);
            foreach (int id in new[] { a, b, c })
            {
                Editor.SetType(id, City);
            }

            Assert.That(ToJson(Network), Is.EqualTo(before));
        }

        [Test]
        public void Loop_MeetsItsOwnHeight()
        {
            int loop = Add(City, (-60, 0, 0), (100, 0, 0), (100, 0.7, 100), (0, 0.7, 100), (0, 0.7, -60));
            AssertMatched();
            string before = ToJson(Network);
            Editor.SetType(loop, City);
            Assert.That(ToJson(Network), Is.EqualTo(before));
        }

        [Test]
        public void SeparateRoads_KeepTheirHeights()
        {
            int first = Add(City, (0, 0, -100), (0, 0, 100));
            int second = Add(City, (-100, 1.2, 0), (100, 1.2, 0));
            Assert.That(HeightAt(first, 100), Is.EqualTo(0));
            Assert.That(HeightAt(second, 100), Is.EqualTo(1.2).Within(1e-9));
        }

        [Test]
        public void LongRowOfCrossings_AllMatch()
        {
            for (int i = 0; i < 6; i++)
            {
                Add(City, (-20, 0.15 * i, 30 * i), (200, 0.15 * i, 30 * i));
                Add(City, (30 * i, 0.9 - 0.15 * i, -20), (30 * i, 0.9 - 0.15 * i, 170));
            }

            Assert.That(Network.Crossings, Has.Count.EqualTo(36));
            AssertMatched();
        }

        [Test]
        public void SplitRoad_DoesNotKeepTheDip()
        {
            int avenue = Add(Avenue, (0, 0, -100), (0, 0, 100));
            int road = Add(City, (-100, 0.8, 0), (100, 0.8, 0));
            int half = Editor.Split(road, 30).RoadId;

            Assert.That(Road(road).Heights, Is.Empty);
            Assert.That(Road(half).Heights, Is.Empty);
            Assert.That(HeightAt(half, 70), Is.EqualTo(0).Within(1e-3));
            Editor.RemoveRoad(avenue);
            Assert.That(HeightAt(half, 70), Is.EqualTo(0.8).Within(1e-9));
        }

        [Test]
        public void MainRoadMadeNarrower_FollowsTheOther()
        {
            int first = Add(Avenue, (0, 0.8, -100), (0, 0.8, 100));
            int second = Add(City, (-100, 0, 0), (100, 0, 0));
            Use(Network);
            EditResult result = Editor.SetType(first, Residential);

            Assert.That(HeightAt(first, 100), Is.EqualTo(0).Within(1e-3));
            Assert.That(result.ChangedRoadIds, Is.EquivalentTo(new[] { first, second }));
            AssertMatched();
        }

        [Test]
        public void MainRoadSplitAtTheCrossing_StaysFlat_AndJoinRestoresBoth()
        {
            int main = Add(Avenue, (0, 0.8, -100), (0, 0.8, 100));
            int side = Add(City, (-100, 0, 0), (100, 0, 0));
            SetHeights(side, (20, 0.1));
            double[] places = { 10, 30, 60, 75, 100, 125, 140, 170 };
            double[] before = places.Select(distance => HeightAt(side, distance)).ToArray();
            int half = Editor.Split(main, 100).RoadId;

            foreach (double distance in new[] { 0.0, 50, 95, 100 })
            {
                Assert.That(HeightAt(main, distance), Is.EqualTo(0.8).Within(1e-3));
                Assert.That(HeightAt(half, 100 - distance), Is.EqualTo(0.8).Within(1e-3));
            }

            Assert.That(places.Select(distance => HeightAt(side, distance)), Is.EqualTo(before).Within(1e-3));
            Editor.Join(End(main).Id);

            Assert.That(Road(main).Corners, Is.Empty);
            Assert.That(Road(side).Heights.Select(height => height.Distance), Is.EqualTo(new[] { 20.0 }));
            Assert.That(HeightAt(main, 100), Is.EqualTo(0.8).Within(1e-3));
            Assert.That(Network.Crossings.Single().Position.Y, Is.EqualTo(0.8).Within(1e-3));
            AssertMatched();
        }

        private double HeightAt(int road, double distance) => Shape(road).Heights.HeightAt(distance);

        private void AssertMatched()
        {
            foreach (RoadCrossing crossing in Network.Crossings.Where(crossing => crossing.IsJunction))
            {
                Assert.That(HeightAt(crossing.FirstRoadId, crossing.FirstDistance), Is.EqualTo(crossing.Position.Y).Within(1e-3));
                Assert.That(HeightAt(crossing.SecondRoadId, crossing.SecondDistance), Is.EqualTo(crossing.Position.Y).Within(1e-3));
            }
        }
    }
}
