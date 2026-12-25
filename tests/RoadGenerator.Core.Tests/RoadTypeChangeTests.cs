using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace RoadGenerator.Core.Tests
{
    /// <summary>種類を直したあとに、引いてある道路を合わせる。</summary>
    public class RoadTypeChangeTests : NetworkFixture
    {
        private List<RoadType> _types;

        private RoadType CityType => _types.Single(type => type.Id == City);

        [SetUp]
        public void CreateTypes()
        {
            _types = StandardRoadTypes.All.ToList();
            Types = new RoadTypeLibrary(_types);
            Use(new RoadNetwork());
        }

        [Test]
        public void FasterRoad_CarriesItsBranches()
        {
            int main = Add(City, (0, 0, 0), (60, 4, 0), (120, 0, 0));
            int branch = Add(Rural, (62, Height(main, 62), 0), (62, 0, 80));
            int twig = Add(Rural, (62, Height(branch, 40), 40), (150, 0, 40));
            int other = Add(Rural, (0, 0, 300), (100, 0, 300));
            Assert.That(Start(twig).OnRoadId, Is.EqualTo(branch));
            Vec3 before = Start(branch).Position;

            EditResult result = Change(type => type.DesignSpeed = 60);

            Assert.That((Start(branch).Position - before).Length, Is.GreaterThan(0.05));
            AssertAttached(Start(branch));
            AssertAttached(Start(twig));
            Assert.That(result.ChangedRoadIds, Is.EqualTo(new[] { main, branch, twig }));
            Assert.That(result.ChangedRoadIds, Does.Not.Contain(other));
        }

        [Test]
        public void RandomRoads_KeepTheirBranches()
        {
            var random = new Random(3);
            int moved = 0;
            for (int i = 0; i < 300; i++)
            {
                CreateTypes();
                int road = AddRandom(random);
                Vec3 at = Shape(road).PointAt(Shape(road).Length * (0.1 + 0.8 * random.NextDouble())).Position;
                int branch = Add(City, (at.X, at.Y, at.Z), (at.X + 30, at.Y, at.Z + 300));
                if (Start(branch).OnRoadId != road)
                {
                    continue;
                }

                Vec3 before = Start(branch).Position;
                Change(type =>
                {
                    type.DesignSpeed = 20 + 10 * random.Next(5);
                    type.Ground.Bands[0].Width = 1 + random.NextDouble() * 6;
                });
                AssertAttached(Start(branch));
                Assert.That(RoadNetworkValidator.Validate(Network, Types), Is.Empty);
                moved += (Start(branch).Position - before).Length > 0.01 ? 1 : 0;
            }

            Assert.That(moved, Is.GreaterThan(20));
        }

        [Test]
        public void SameType_ChangesNothing()
        {
            int main = Add(City, (0, 0, 0), (60, 4, 0), (120, 0, 70));
            SetHeights(main, (20, 3));
            Add(Rural, (30, Height(main, 30), 0), (30, 0, -80));
            Road(main).Ranges.Add(new RoadRange { Kind = RangeKind.NoKerb, Start = 20, End = 40 });
            string before = ToJson(Network);

            Change(type => { });

            Assert.That(ToJson(Network), Is.EqualTo(before));
        }

        [Test]
        public void UnusedType_ChangesNoRoad()
        {
            Add(Rural, (0, 0, 0), (100, 0, 0));
            Assert.That(Change(type => type.DesignSpeed = 60).ChangedRoadIds, Is.Empty);
        }

        [Test]
        public void DeletedType_KeepsTheBranchOnTheRoad()
        {
            int main = Add(City, (0, 0, 0), (60, 4, 0), (120, 0, 0));
            int branch = Add(Rural, (62, Height(main, 62), 0), (62, 0, 80));

            RoadType before = CityType.Clone();
            _types.RemoveAll(type => type.Id == City);
            Editor.TypeChanged(before);

            AssertAttached(Start(branch));
            Assert.That(Shape(main), Is.Not.Null);
        }

        [Test]
        public void MainRoadMadeNarrower_FollowsTheOther()
        {
            int first = Add("residential", (-100, 0, 0), (100, 0, 0));
            int second = Add(City, (0, 0.8, -100), (0, 0.8, 100));
            Use(Network);
            Assert.That(Height(first, 100), Is.EqualTo(0.8).Within(1e-3));

            EditResult result = Change(type => type.Ground.Bands.ForEach(band => band.Width *= 0.2));
            Assert.That(Height(first, 100), Is.EqualTo(0).Within(1e-3));
            Assert.That(Height(second, 100), Is.EqualTo(0).Within(1e-3));
            Assert.That(result.ChangedRoadIds, Is.EqualTo(new[] { first, second }));
        }

        [Test]
        public void Ranges_Stay()
        {
            int road = Add(City, (0, 0, 0), (100, 0, 0));
            Road(road).Ranges.Add(new RoadRange { Kind = RangeKind.NoKerb, Start = 20, End = 40 });
            Road(road).Ranges.Add(new RoadRange { Kind = RangeKind.NoSidewalk, Start = 60, End = 100 });
            Change(type => type.DesignSpeed = 60);

            Assert.That(
                Road(road).Ranges.Select(range => (Math.Round(range.Start, 9), Math.Round(range.End, 9))),
                Is.EqualTo(new[] { (20.0, 40.0), (60.0, 100.0) }));
        }

        private EditResult Change(Action<RoadType> edit)
        {
            RoadType before = CityType.Clone();
            edit(CityType);
            return Editor.TypeChanged(before);
        }

        private double Height(int road, double distance) => Shape(road).PointAt(distance).Position.Y;

        private int AddRandom(Random random)
        {
            var points = new List<Vec3> { new Vec3(0, 0, 0) };
            double direction = 0;
            for (int i = 1; i < 5; i++)
            {
                direction += (random.NextDouble() - 0.5) * 2.6;
                double length = 20 + random.NextDouble() * 80;
                points.Add(points[i - 1] + new Vec3(
                    length * Math.Cos(direction), (random.NextDouble() - 0.5) * 0.12 * length,
                    length * Math.Sin(direction)));
            }

            return Editor.AddRoad(City, points).RoadId;
        }
    }
}
