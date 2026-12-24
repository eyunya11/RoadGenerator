using System;
using System.Linq;
using NUnit.Framework;

namespace RoadGenerator.Core.Tests
{
    public class RoadStraightenTests : TidyingFixture
    {
        [Test]
        public void WholeRoad_BecomesALine()
        {
            int road = Add(City, (0, 0, 0), (50, 0, 0), (50, 2, 50));
            SetHeights(road, (30, 5));
            Assert.That(RoadTidying.Straighten(Editor, Whole(road)).Success, Is.True);

            Assert.That(Road(road).Corners, Is.Empty);
            Assert.That(Road(road).Heights, Is.Empty);
            Assert.That(Shape(road).Length, Is.EqualTo(70.710678).Within(1e-6));
            Assert.That(Shape(road).Heights.KeyDistances, Is.Empty);
        }

        [Test]
        public void BetweenTwoCorners_KeepsTheRest()
        {
            int road = Add(City, (0, 0, 0), (50, 1, 0), (100, 5, 30), (150, 3, 0), (200, 0, 50), (260, 0, 50));
            RoadEditing.SetRadius(Editor, new[] { RoadPointId.Corner(road, 0) }, 12);
            double after = Shape(road).Plan.Corners[2].MiddleDistance;
            double length = Shape(road).Length;
            SetHeights(road, (10, 1), (after - 10, 9), (length - 5, 2));
            Vec3[] before = Road(road).Corners.Select(corner => corner.Position).ToArray();

            RoadTidying.Straighten(Editor, Between(RoadPointId.Corner(road, 0), RoadPointId.Corner(road, 2)));

            Assert.That(
                Road(road).Corners.Select(corner => corner.Position),
                Is.EqualTo(new[] { before[0], before[2], before[3] }));
            Assert.That(Road(road).Corners[0].Radius, Is.EqualTo(12));
            RoadHeight[] heights = Road(road).Heights.OrderBy(height => height.Distance).ToArray();
            Assert.That(heights.Select(height => height.Height), Is.EqualTo(new[] { 1.0, 2 }));
            Assert.That(heights[0].Distance, Is.EqualTo(10).Within(1e-6));
            Assert.That(heights[1].Distance, Is.EqualTo(Shape(road).Length - 5).Within(1e-6));
        }

        [Test]
        public void TwoRoads_TakeTheThirdAlong()
        {
            int first = Add(City, (0, 0, 0), (50, 0, 40), (100, 6, 0));
            int second = Add(Rural, (200, 4, 0), (150, 0, 40), (100, 6, 0));
            int third = Add(City, (100, 6, 0), (100, 0, -80));
            double share = Shape(first).Length / (Shape(first).Length + Shape(second).Length);

            EditResult result = RoadTidying.Straighten(Editor, Whole(first, second));

            AssertNear(End(first).Position, new Vec3(200 * share, 4 * share, 0));
            Assert.That(Start(third), Is.SameAs(End(first)));
            Assert.That(End(second), Is.SameAs(End(first)));
            Assert.That(Road(second).Corners, Is.Empty);
            Assert.That(result.ChangedRoadIds, Is.EqualTo(new[] { first, second, third }));
            Assert.That(Shape(first).Heights.SteepestGrade, Is.EqualTo(0.02).Within(1e-9));
            Assert.That(Shape(second).Heights.SteepestGrade, Is.EqualTo(-0.02).Within(1e-9));
        }

        [Test]
        public void Branch_StaysOnTheRoad()
        {
            int road = Add(City, (0, 0, 0), (60, 0, 0), (60, 0, 60));
            Vec3 place = Shape(road).PointAt(40).Position;
            int branch = Add(Rural, (place.X, 0, place.Z), (120, 0, -20));
            Assert.That(Start(branch).OnRoadId, Is.EqualTo(road));

            RoadTidying.Straighten(Editor, Whole(road));
            AssertAttached(Start(branch));
        }

        [Test]
        public void Loop_IsRefused()
        {
            int road = Add(City, (0, 0, 0), (100, 0, 0), (100, 0, 100), (0, 0, 0));
            RoadPath path = Whole(road);
            EditPreview preview = RoadEditing.Preview(Network, Types, editor => RoadTidying.Straighten(editor, path));
            Assert.That(preview.Error, Is.EqualTo(EditError.TooShort));
        }
    }
}
