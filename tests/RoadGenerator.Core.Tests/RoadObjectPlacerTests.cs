using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace RoadGenerator.Core.Tests
{
    public class RoadObjectPlacerTests
    {
        private RoadType _type;

        [SetUp]
        public void SetUp()
        {
            _type = TestRoads.Type("city-two-lane");
            _type.StreetTree.IsOn = true;
        }

        [Test]
        public void StandardTypes_HaveNone() =>
            Assert.That(StandardRoadTypes.All.SelectMany(type => Place(type, 100)), Is.Empty);

        [Test]
        public void Trees_StandOnTheSidewalk()
        {
            IReadOnlyList<PlacedObject> trees = Place(_type, 100);

            Assert.That(trees.Select(tree => tree.Kind), Is.All.EqualTo(RoadObjectKind.StreetTree));
            Assert.That(trees.Select(tree => tree.Side).Take(5), Is.All.EqualTo(RoadSide.Left));
            Assert.That(trees.Select(tree => tree.Side).Skip(5), Is.All.EqualTo(RoadSide.Right));
            AssertDistances(trees, RoadSide.Left, 10, 30, 50, 70, 90);
            AssertDistances(trees, RoadSide.Right, 10, 30, 50, 70, 90);

            // 車道の端は中心から3.5 mで、2 %下がっている。
            double height = _type.Ground.SidewalkHeight - 0.07;
            AssertNear(trees[0].Position, new Vec3(10, height, 4.25));
            AssertNear(trees[5].Position, new Vec3(10, height, -4.25));
            Assert.That((trees[0].ToRoad - new Vec2(0, -1)).Length, Is.LessThan(1e-9));
            Assert.That((trees[5].ToRoad - new Vec2(0, 1)).Length, Is.LessThan(1e-9));
        }

        [TestCase(40, 60, 10, 30, 70, 90)]
        [TestCase(32.1, 47.9, 10, 30, 50, 70, 90)]
        [TestCase(31.9, 48.1, 10, 70, 90)]
        [TestCase(0, 9, 30, 50, 70, 90)]
        public void Trees_StayAwayFromTheMouths(double start, double end, params double[] expected)
        {
            IReadOnlyList<PlacedObject> trees = RoadObjectPlacer.Place(
                TestRoads.Shape(_type, new Vec3(0, 0, 0), new Vec3(100, 0, 0)), _type, Array.Empty<RoadRange>(),
                MeshQuality.Realistic, new RoadExtras(new[] { new RoadGap(start, end) }, new RoadMark[0]));
            AssertDistances(trees, RoadSide.Left, expected);
            AssertDistances(trees, RoadSide.Right, expected);
        }

        [Test]
        public void Lights_KeepAwayFromTheTrees()
        {
            _type.StreetLight.IsOn = true;
            _type.StreetLight.Side = RoadSide.Left;
            IReadOnlyList<PlacedObject> all = Place(_type, 200);
            PlacedObject[] lights = all.Where(item => item.Kind == RoadObjectKind.StreetLight).ToArray();

            AssertDistances(lights, RoadSide.Left, 20, 60, 100, 140, 180);
            AssertDistances(lights, RoadSide.Right);
            Assert.That(lights[0].Position.Z, Is.EqualTo(4).Within(1e-9));
            Assert.That(all.Except(lights).All(tree => lights.All(light => Math.Abs(tree.Distance - light.Distance) > 5)));
        }

        [Test]
        public void WithoutASidewalk_StandOutsideTheRoad()
        {
            RoadType rural = TestRoads.Type("rural-two-lane");
            rural.StreetTree.IsOn = true;
            AssertNear(Place(rural, 100)[0].Position, new Vec3(10, -0.07, 4.25));

            RoadRange bare = Range(RangeKind.NoSidewalk, 25, 55, RoadSide.Left);
            IReadOnlyList<PlacedObject> trees = Place(_type, 100, bare);
            AssertNear(trees[1].Position, new Vec3(30, -0.07, 4.25));
            AssertNear(trees[6].Position, new Vec3(30, _type.Ground.SidewalkHeight - 0.07, -4.25));
        }

        [Test]
        public void Gutter_IsPassedToReachTheSidewalk()
        {
            _type.Ground.Bands.Insert(1, new SectionBand { Kind = BandKind.Gutter, Width = 0.5 });

            Assert.That(Place(_type, 100)[0].Position.Z, Is.EqualTo(4.75).Within(1e-9));
        }

        [Test]
        public void Ranges_TurnThemOffAndOn()
        {
            RoadRange off = Trees(25, 55, RoadSide.Both, false);
            AssertDistances(Place(_type, 100, off), RoadSide.Left, 10, 70, 90);
            AssertDistances(Place(_type, 100, off), RoadSide.Right, 10, 70, 90);
            AssertDistances(Place(_type, 100, off, Trees(45, 80, RoadSide.Right, true)), RoadSide.Right, 10, 50, 70, 90);
            AssertDistances(Place(_type, 100, Trees(45, 80, RoadSide.Right, true), off), RoadSide.Right, 10, 70, 90);

            RoadRange lights = Trees(0, 100, RoadSide.Both, false);
            lights.Object = RoadObjectKind.StreetLight;
            Assert.That(Place(_type, 100, lights), Has.Count.EqualTo(10));

            _type.StreetTree.IsOn = false;
            _type.StreetTree.Side = RoadSide.Right;
            IReadOnlyList<PlacedObject> trees = Place(_type, 100, Trees(25, 55, RoadSide.Left, true));
            AssertDistances(trees, RoadSide.Left, 30, 50);
            AssertDistances(trees, RoadSide.Right);
        }

        [TestCase(RoadForm.Auto, true, true)]
        [TestCase(RoadForm.Ground, true, true)]
        [TestCase(RoadForm.Bridge, false, true)]
        [TestCase(RoadForm.Tunnel, false, false)]
        public void Form_DecidesWhatFits(RoadForm form, bool hasTrees, bool hasLights)
        {
            _type.StreetLight.IsOn = true;
            RoadRange range = Range(RangeKind.Form, 0, 100, RoadSide.Both);
            range.Form = form;
            IReadOnlyList<PlacedObject> all = Place(_type, 100, range);

            Assert.That(all.Any(item => item.Kind == RoadObjectKind.StreetTree), Is.EqualTo(hasTrees));
            Assert.That(all.Any(item => item.Kind == RoadObjectKind.StreetLight), Is.EqualTo(hasLights));
        }

        [Test]
        public void SharpCorners_NeverPutThemOnTheRoad()
        {
            // 歩道のない道では道路の外に立つので、角の内側に入りやすい。
            _type = TestRoads.Type("rural-two-lane");
            _type.StreetTree.IsOn = true;
            _type.StreetTree.Spacing = 3;
            var random = new Random(7);
            int skipped = 0;
            for (int i = 0; i < 50; i++)
            {
                RoadCorner[] corners = Enumerable.Range(1, 4).Select(n => new RoadCorner
                {
                    Position = new Vec3(n * 25, 0, (n % 2) * (10 + random.NextDouble() * 60)),
                    Mode = CornerMode.Fixed,
                    Radius = random.NextDouble() * 5,
                }).ToArray();
                RoadShape shape = TestRoads.Shape(_type, new Vec3(0, 0, 0), corners, new Vec3(125, 0, 0));
                IReadOnlyList<PlacedObject> trees =
                    RoadObjectPlacer.Place(shape, _type, new RoadRange[0], MeshQuality.Realistic);

                skipped += 2 * (int)Math.Ceiling((shape.Length - 1.5) / 3) - trees.Count;
                Assert.That(trees.All(tree => shape.Plan.Nearest(tree.Position.Plan).Gap > 4.239), $"{i}");
            }

            Assert.That(skipped, Is.Positive);
        }

        [Test]
        public void LongerRoad_LeavesTheOthersInPlace()
        {
            Vec3[] shorter = Place(_type, 100).Select(tree => tree.Position).ToArray();
            Vec3[] longer = Place(_type, 137).Select(tree => tree.Position).ToArray();

            Assert.That(shorter.All(position => longer.Any(other => (other - position).Length < 1e-9)));
            Assert.That(Place(_type, 100).Select(tree => tree.Position), Is.EqualTo(shorter));
        }

        [TestCase(0, 0.75)]
        [TestCase(-20, 0.75)]
        [TestCase(double.NaN, 0.75)]
        [TestCase(double.PositiveInfinity, 0.75)]
        [TestCase(20, double.NaN)]
        [TestCase(20, -1)]
        public void BadNumbers_PlaceNothing(double spacing, double distance)
        {
            _type.StreetTree.Spacing = spacing;
            _type.StreetTree.EdgeDistance = distance;

            Assert.That(Place(_type, 100), Is.Empty);
        }

        [Test]
        public void ShortRoadAndQuality_PlaceNothing()
        {
            Assert.That(Place(_type, 5), Is.Empty);
            Assert.That(
                RoadObjectPlacer.Place(
                    TestRoads.Straight(_type), _type, new RoadRange[0], new MeshQuality { Objects = false }),
                Is.Empty);
            Assert.That(MeshQuality.Realistic.Objects && MeshQuality.Simple.Objects);
        }

        [Test]
        public void Rows_BelongToTheirType()
        {
            Assert.That(_type.RowFor(RoadObjectKind.StreetTree), Is.SameAs(_type.StreetTree));
            Assert.That(_type.RowFor(RoadObjectKind.StreetLight), Is.SameAs(_type.StreetLight));

            RoadType copy = _type.Clone();
            copy.StreetTree.Spacing = 5;
            copy.StreetLight.IsOn = true;
            Assert.That(_type.StreetTree.Spacing, Is.EqualTo(20));
            Assert.That(_type.StreetLight.IsOn, Is.False);
        }

        [Test]
        public void OneSidedRow_MakesTheTypeOneSided()
        {
            _type.StreetLight.Side = RoadSide.Left;
            Assert.That(_type.IsSymmetric, Is.True);

            _type.StreetLight.IsOn = true;
            Assert.That(_type.IsSymmetric, Is.False);
        }

        private static IReadOnlyList<PlacedObject> Place(RoadType type, double length, params RoadRange[] ranges) =>
            RoadObjectPlacer.Place(TestRoads.Straight(type, length), type, ranges, MeshQuality.Realistic);

        private static RoadRange Range(RangeKind kind, double start, double end, RoadSide side) =>
            new RoadRange { Kind = kind, Start = start, End = end, Side = side };

        private static RoadRange Trees(double start, double end, RoadSide side, bool isOn)
        {
            RoadRange range = Range(RangeKind.Objects, start, end, side);
            range.IsOn = isOn;
            return range;
        }

        private static void AssertDistances(IEnumerable<PlacedObject> all, RoadSide side, params double[] distances) =>
            Assert.That(
                all.Where(item => item.Side == side).Select(item => item.Distance), Is.EqualTo(distances).Within(1e-9));

        private static void AssertNear(Vec3 actual, Vec3 expected) =>
            Assert.That((actual - expected).Length, Is.LessThan(1e-9), $"{actual.X} {actual.Y} {actual.Z}");
    }
}
