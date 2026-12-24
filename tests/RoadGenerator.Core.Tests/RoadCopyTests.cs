using System;
using System.Linq;
using NUnit.Framework;

namespace RoadGenerator.Core.Tests
{
    public class RoadCopyTests : TidyingFixture
    {
        [TestCase(10, "0,-10 60,-10 60,50", 30)]
        [TestCase(-10, "0,10 40,10 40,50", 10)]
        public void Copy_KeepsTheGapInACurve(double gap, string expected, double radius)
        {
            int road = Add(City, (0, 0, 0), (50, 1, 0), (50, 2, 50));
            RoadEditing.SetRadius(Editor, new[] { RoadPointId.Corner(road, 0) }, 20);
            string before = ToJson(Network);
            int copy = Copy(Whole(road), gap, 5);

            Assert.That(PointsOf(copy), Is.EqualTo(expected));
            Assert.That(Road(copy).Corners[0].Radius, Is.EqualTo(radius).Within(1e-9));
            Assert.That(Road(copy).Corners[0].Position.Y, Is.EqualTo(6));
            Assert.That((Start(copy).Position.Y, End(copy).Position.Y), Is.EqualTo((5.0, 7.0)));

            Editor.RemoveRoad(copy);
            Network.NextId -= 3;
            Assert.That(ToJson(Network), Is.EqualTo(before));
        }

        [Test]
        public void Reversed_IsAtTheSamePlace()
        {
            int road = Add(City, (0, 0, 0), (50, 1, 0), (50, 2, 50));
            SetHeights(road, (20, 9));
            int copy = Copy(Whole(road), 10);
            string forward = PointsOf(copy);
            Vec3 place = Shape(copy).PointAt(Road(copy).Heights.Single().Distance).Position;
            Editor.RemoveRoad(copy);

            copy = Copy(Whole(road), 10, 0, true);
            Assert.That(PointsOf(copy), Is.EqualTo(string.Join(" ", forward.Split(' ').Reverse())));
            AssertNear(Shape(copy).PointAt(Road(copy).Heights.Single().Distance).Position, place);
        }

        [Test]
        public void SeveralRoads_AreCopiedToOneSide([Values] bool isReversed)
        {
            int first = Add(City, (0, 0, 0), (50, 0, 0));
            int second = Add(Rural, (90, 0, 40), (50, 0, 0));
            Copy(Whole(first, second), 10, 0, isReversed);

            Road[] copies = Network.Roads.Where(road => road.Id != first && road.Id != second).ToArray();
            Assert.That(copies.Select(road => road.TypeId), Is.EquivalentTo(new[] { City, Rural }));
            Assert.That(Network.Nodes, Has.Count.EqualTo(6));

            // 折れている継ぎ目では、ずらした線の交点を共有する。
            RoadNode joint = Network.Nodes.Single(node => copies.All(road =>
                road.StartNodeId == node.Id || road.EndNodeId == node.Id));
            AssertNear(joint.Position, new Vec3(50 + 10 * Math.Tan(Math.PI / 8), 0, -10));
            foreach (Road copy in copies)
            {
                int source = copy.TypeId == City ? first : second;
                RoadPoint middle = Shape(copy.Id).PointAt(20);
                Assert.That(Shape(source).Plan.Nearest(middle.Position.Plan).Gap, Is.EqualTo(10).Within(1e-6));

                // 2本目は逆向きなので、写しも逆向き。
                bool isSame = Vec2.Dot(middle.Direction, Shape(source).PointAt(20).Direction) > 0;
                Assert.That(isSame, Is.EqualTo(!isReversed));
            }
        }

        [Test]
        public void Loop_StaysClosed()
        {
            int road = Add(City, (0, 0, 0), (100, 0, 0), (100, 0, 100), (0, 0, 100), (0, 0, 0));
            int copy = Copy(Whole(road), 10);
            Assert.That(Start(copy), Is.SameAs(End(copy)));
            AssertNear(Start(copy).Position, new Vec3(-10, 0, -10));
        }

        [Test]
        public void Hill_IsCopied()
        {
            int road = Add(City, (0, 0, 0), (200, 0, 0));
            SetHeights(road, (100, 4));
            Road(road).HasCollider = false;
            Road(road).Ranges.Add(new RoadRange { Start = 10, End = 20 });
            int copy = Copy(Whole(road), 10);

            Assert.That(Road(copy).Heights.Single().Distance, Is.EqualTo(100).Within(1e-6));
            Assert.That(Road(copy).Heights.Single().Height, Is.EqualTo(4));
            Assert.That(Road(copy).HasCollider, Is.False);
            Assert.That(Road(copy).Ranges, Is.Empty);
        }

        [Test]
        public void HillInACurve_IsAtTheSamePlace()
        {
            int road = Add(City, (0, 0, 0), (100, 0, 0), (100, 0, 100));
            RoadEditing.SetRadius(Editor, new[] { RoadPointId.Corner(road, 0) }, 60);
            double place = Shape(road).Plan.Corners[0].StartDistance + 20;
            SetHeights(road, (place, 4));
            int copy = Copy(Whole(road), 10);

            Vec2 found = Shape(copy).PointAt(Road(copy).Heights.Single().Distance).Position.Plan;
            Assert.That((found - Shape(road).PointAt(place).Position.Plan).Length, Is.EqualTo(10).Within(1e-6));
        }

        [Test]
        public void FreeCorners_KeepTheGap()
        {
            var random = new Random(3);
            int tested = 0;
            while (tested < 300)
            {
                Use(new RoadNetwork());
                double turn = (0.3 + random.NextDouble() * 1.8) * (random.Next(2) * 2 - 1);
                double first = 60 + random.NextDouble() * 60;
                double second = 60 + random.NextDouble() * 60;
                double start = 30 + random.NextDouble() * 25;
                double end = 30 + random.NextDouble() * 25;
                var corner = new RoadCorner
                {
                    Position = new Vec3(first, 0, 0), Mode = CornerMode.Free, StartLength = start, EndLength = end,
                    StartHandle = start * (0.2 + 0.5 * random.NextDouble()),
                    EndHandle = end * (0.2 + 0.5 * random.NextDouble()),
                };
                int road = Editor.AddRoad(
                    City, new Vec3(0, 0, 0), new[] { corner },
                    new Vec3(first + second * Math.Cos(turn), 0, second * Math.Sin(turn))).RoadId;
                PlanCurve plan = Shape(road).Plan;
                if (plan.Corners[0].Radius < 18)
                {
                    continue;
                }

                tested++;
                RoadShape copy = Shape(Copy(Whole(road), 13 * (random.Next(2) * 2 - 1)));
                for (int i = 0; i <= 20; i++)
                {
                    double gap = plan.Nearest(copy.PointAt(copy.Length * i / 20).Position.Plan).Gap;
                    Assert.That(gap, Is.EqualTo(13).Within(2.5), $"{tested} 本目");
                }
            }
        }

        [Test]
        public void BadPlans_ChangeNothing()
        {
            int road = Add(City, (0, 0, 0), (50, 0, 0), (100, 0, 30), (150, 0, 0));
            RoadPath path = Whole(road);
            Refuse(EditError.NotFound, path, new CopyPlan());
            Refuse(EditError.NotFinite, path, new CopyPlan { Gap = double.NaN });
            Refuse(EditError.NotFinite, path, new CopyPlan { Gap = 5, Height = double.NaN });
            Refuse(EditError.UnknownType, path, new CopyPlan { Gap = 5, TypeId = "gone" });
            Refuse(
                EditError.NoPath, Between(RoadPointId.Corner(road, 0), RoadPointId.Corner(road, 1)),
                new CopyPlan { Gap = 5 });

            Use(new RoadNetwork());
            int folded = Add(City, (0, 0, 0), (100, 0, 0), (0, 0, 0.5));
            Refuse(EditError.TooSharp, Whole(folded), new CopyPlan { Gap = 5 });
        }

        [Test]
        public void HeightAlone_MakesADeckAbove()
        {
            int road = Add(City, (0, 0, 0), (50, 0, 0), (50, 0, 50));
            int copy = Copy(Whole(road), 0, 6);
            Assert.That(PointsOf(copy), Is.EqualTo(PointsOf(road)));
            Assert.That(Start(copy).Position.Y, Is.EqualTo(6));
        }

        private void Refuse(EditError error, RoadPath path, CopyPlan plan) =>
            AssertRefused(error, () => RoadTidying.CopyParallel(Editor, path, plan));

        private int Copy(RoadPath path, double gap, double height = 0, bool isReversed = false)
        {
            EditResult result = RoadTidying.CopyParallel(
                Editor, path, new CopyPlan { Gap = gap, Height = height, IsReversed = isReversed });
            Assert.That(result.Success, result.Error.ToString());
            return result.RoadId;
        }

        private string PointsOf(int road) => string.Join(" ", Road(road).Corners.Select(corner => corner.Position)
            .Prepend(Start(road).Position).Append(End(road).Position).Select(point => FormattableString.Invariant(
                $"{Math.Round(point.X, 6) + 0.0},{Math.Round(point.Z, 6) + 0.0}")));
    }
}
