using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace RoadGenerator.Core.Tests
{
    public class RoadConnectTests : NetworkFixture
    {
        // 1本目の端は、いつも (50, 0) で +X を向く。
        [TestCase(100, 50, 0, -1, "100,0", 50)]
        [TestCase(50, 40, 1, 0, "70,0 70,40", 20)]
        [TestCase(150, 40, -1, 0, "79,0 121,40", 0)]
        [TestCase(150, 0, -1, 0, "", 0)]
        public void Connect_ChoosesTheCorners(
            double x, double z, double directionX, double directionZ, string expected, double radius)
        {
            (int first, int second) = AddTwo(x, z, directionX, directionZ);
            EditResult result = RoadTidying.Connect(Editor, End(first).Id, End(second).Id, "residential");

            Assert.That(result.Success, result.Error.ToString());
            Assert.That(Network.Roads, Has.Count.EqualTo(3));
            Road road = Road(result.RoadId);
            Assert.That((road.StartNodeId, road.EndNodeId), Is.EqualTo((End(first).Id, End(second).Id)));
            string corners = string.Join(" ", road.Corners.Select(c => FormattableString.Invariant(
                $"{Math.Round(c.Position.X, 6)},{Math.Round(c.Position.Z, 6)}")));
            Assert.That(corners, Is.EqualTo(expected));
            Assert.That(road.Corners.All(corner => corner.Mode == CornerMode.Largest));
            if (radius > 0)
            {
                Assert.That(
                    Shape(road.Id).Plan.Corners.Select(c => c.Radius), Is.All.EqualTo(radius).Within(1e-6));
            }
        }

        [Test]
        public void TightCorner_BecomesTwo()
        {
            (int first, int second) = AddTwo(51, 60, 0, -1);
            EditResult result = RoadTidying.Connect(Editor, End(first).Id, End(second).Id, "residential");
            Assert.That(Road(result.RoadId).Corners, Has.Count.EqualTo(2));
            Assert.That(Shape(result.RoadId).Plan.Corners.Min(c => c.Radius), Is.GreaterThan(10));
        }

        [Test]
        public void SameType_BecomesOneRoad()
        {
            (int first, int second) = AddTwo(150, 40, -1, 0);
            EditResult result = RoadTidying.Connect(Editor, End(first).Id, End(second).Id, City);
            Assert.That(Network.Roads.Single().Id, Is.EqualTo(first));
            Assert.That(result.ChangedRoadIds, Is.EqualTo(new[] { first, second }));
        }

        [Test]
        public void BothEndsOfOneRoad_BecomeALoop()
        {
            int road = Add(City, (0, 0, 0), (100, 0, 0), (100, 2, 60), (0, 2, 60));
            RoadTidying.Connect(Editor, Start(road).Id, End(road).Id, City);
            Assert.That(Network.Roads, Has.Count.EqualTo(1));
            Assert.That(Start(road), Is.SameAs(End(road)));
        }

        [Test]
        public void DifferentHeights_GiveOneGrade()
        {
            int first = Add(City, (0, 1, 0), (50, 1, 0));
            int second = Add(City, (150, 5, 90), (150, 5, 40));
            int road = RoadTidying.Connect(Editor, End(first).Id, End(second).Id, "residential").RoadId;
            Assert.That(Start(road).Position.Y, Is.EqualTo(1));
            Assert.That(End(road).Position.Y, Is.EqualTo(5));
            Assert.That(Shape(road).Heights.KeyDistances, Is.Empty);
        }

        [Test]
        public void RandomEnds_JoinWithoutAKink()
        {
            var random = new Random(4);
            int made = 0;
            for (int i = 0; i < 500; i++)
            {
                Use(new RoadNetwork());
                double turn = random.NextDouble() * 2 * Math.PI;
                (int first, int second) = AddTwo(
                    50 + random.NextDouble() * 200, 20 + random.NextDouble() * 200, Math.Cos(turn), Math.Sin(turn));
                EditResult result = RoadTidying.Connect(Editor, End(first).Id, End(second).Id, "residential");
                if (!result.Success)
                {
                    Assert.That(result.Error, Is.EqualTo(EditError.TooSharp));
                    continue;
                }

                made++;
                RoadShape road = Shape(result.RoadId);
                AssertSameDirection(Shape(first).PointAt(1e9).Direction, road.PointAt(0).Direction);
                AssertSameDirection(Shape(second).PointAt(1e9).Direction * -1, road.PointAt(road.Length).Direction);
            }

            // 残りは、互いに背を向けていて、折り返さないとつなげない。
            Assert.That(made, Is.GreaterThan(400));
        }

        /// <summary>切り離した端は、同じ場所にほかの端が残っている。</summary>
        [Test]
        public void DetachedEnd_IsNotMistakenForItsNeighbour([Values] bool isFirst)
        {
            int left = Add(City, (-80, 0, 0), (0, 0, 0));
            int up = Add(Rural, (0, 0, 0), (0, 0, 100));
            int far = Add(City, (80, 0, -160), (80, 0, -80));
            int joint = Start(up).Id;
            Assert.That(Editor.Detach(joint, up).Success);
            int detached = Start(up).Id;
            Assert.That(detached, Is.Not.EqualTo(End(left).Id));

            EditResult result = isFirst
                ? RoadTidying.Connect(Editor, detached, End(far).Id, City)
                : RoadTidying.Connect(Editor, End(far).Id, detached, City);

            Assert.That(result.Success, result.Error.ToString());
            Assert.That(Road(left).Corners, Is.Empty);
            Assert.That(result.RoadId, Is.EqualTo(far));
            Assert.That(End(far), Is.SameAs(Start(up)));
        }

        [Test]
        public void EndsBackToBack_AreTooSharp()
        {
            int first = Add(City, (0, 0, 0), (50, 0, 0));
            int second = Add(City, (100, 0, 0), (150, 0, 0));
            AssertRefused(
                EditError.TooSharp, () => RoadTidying.Connect(Editor, Start(first).Id, End(second).Id, City));
        }

        [Test]
        public void OtherPoints_AreRefused()
        {
            int first = Add(City, (0, 0, 0), (50, 0, 0));
            int second = Add(Rural, (50, 0, 0), (100, 0, 0));
            int branch = Add(City, (25, 0, 0), (25, 0, 50));
            int free = End(second).Id;
            foreach (int bad in new[] { End(first).Id, Start(branch).Id, free, 99 })
            {
                AssertRefused(EditError.NotFound, () => RoadTidying.Connect(Editor, free, bad, City));
            }

            Assert.That(RoadTidying.CanConnect(Network, free), Is.True);
            Assert.That(RoadTidying.CanConnect(Network, Start(branch).Id), Is.False);
            AssertRefused(EditError.UnknownType, () => RoadTidying.Connect(Editor, free, End(branch).Id, "gone"));
        }

        /// <summary>長さ50 mの2本。2本目の終点の位置と、そこから先へ延びる向きを渡す。</summary>
        private (int First, int Second) AddTwo(double x, double z, double directionX, double directionZ) => (
            Add(City, (0, 0, 0), (50, 0, 0)),
            Add(City, (x - directionX * 50, 0, z - directionZ * 50), (x, 0, z)));

        private static void AssertSameDirection(Vec2 a, Vec2 b) =>
            Assert.That(Math.Abs(Math.Atan2(Vec2.Cross(a, b), Vec2.Dot(a, b))), Is.LessThan(0.1 * Math.PI / 180));
    }
}
