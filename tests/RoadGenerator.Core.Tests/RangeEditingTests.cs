using System;
using System.Linq;
using NUnit.Framework;

namespace RoadGenerator.Core.Tests
{
    public class RangeEditingTests
    {
        private const string City = "city-two-lane";

        private RoadTypeLibrary _types;
        private RoadNetwork _network;
        private RoadNetworkEditor _editor;

        [SetUp]
        public void SetUp()
        {
            _types = new RoadTypeLibrary(StandardRoadTypes.All);
            _network = new RoadNetwork();
            _editor = new RoadNetworkEditor(_network, _types);
        }

        [TestCase(100, 50, 45, 55)]
        [TestCase(100, 2, 0, 10)]
        [TestCase(100, 99, 90, 100)]
        [TestCase(6, 3, 0, 6)]
        public void CreateAt_FitsInTheRoad(double length, double distance, double start, double end)
        {
            RoadShape shape = TestRoads.Straight(TestRoads.Type(City), length);

            RoadRange range = RangeEditing.CreateAt(shape, distance, RangeKind.NoKerb, RoadSide.Left);

            Assert.That(range.Start, Is.EqualTo(start).Within(1e-9));
            Assert.That(range.End, Is.EqualTo(end).Within(1e-9));
            Assert.That(range.Kind, Is.EqualTo(RangeKind.NoKerb));
            Assert.That(range.Side, Is.EqualTo(RoadSide.Left));
        }

        [TestCase(RoadObjectKind.StreetTree, 20)]
        [TestCase(RoadObjectKind.StreetLight, 40)]
        [TestCase(RoadObjectKind.StreetTree, 7)]
        [TestCase(RoadObjectKind.StreetTree, 200)]
        public void CreateObjects_AlwaysHoldsOne(RoadObjectKind kind, double spacing)
        {
            RoadType type = TestRoads.Type(City);
            type.RowFor(kind).Spacing = spacing;
            RoadShape shape = TestRoads.Straight(type, 200);

            for (double distance = 0; distance <= 200; distance += 0.25)
            {
                RoadRange range = RangeEditing.CreateObjects(shape, type, kind, distance, RoadSide.Left);
                range.IsOn = true;
                Assert.That((range.Kind, range.Object, range.Side), Is.EqualTo((RangeKind.Objects, kind, RoadSide.Left)));
                Assert.That(range.End - range.Start, Is.EqualTo(Math.Max(10, spacing)).Within(1e-9));
                Assert.That(range.Start, Is.LessThanOrEqualTo(distance).And.GreaterThanOrEqualTo(0));
                Assert.That(range.End, Is.GreaterThanOrEqualTo(distance).And.LessThanOrEqualTo(200));
                Assert.That(
                    RoadObjectPlacer.Place(shape, type, new[] { range }, MeshQuality.Realistic),
                    Is.Not.Empty, $"{distance}");
            }
        }

        [Test]
        public void CreateAt_ChangesTheLookAtOnce()
        {
            RoadShape shape = TestRoads.Straight(TestRoads.Type(City));

            RoadRange center = RangeEditing.CreateAt(shape, 50, RangeKind.CenterLine, RoadSide.Both);
            RoadRange lane = RangeEditing.CreateAt(shape, 50, RangeKind.LaneLine, RoadSide.Left);
            RoadRange outer = RangeEditing.CreateAt(shape, 50, RangeKind.OuterLine, RoadSide.Right);
            RoadRange form = RangeEditing.CreateAt(shape, 50, RangeKind.Form, RoadSide.Both);

            Assert.That((center.Style, center.Color), Is.EqualTo((LineStyle.Solid, LineColor.Orange)));
            Assert.That((lane.Style, lane.Color), Is.EqualTo((LineStyle.Solid, LineColor.Orange)));
            Assert.That(lane.Side, Is.EqualTo(RoadSide.Both), "左右がない変更は、クリックした側に関係なく真ん中に描く");
            Assert.That(outer.Style, Is.EqualTo(LineStyle.None));
            Assert.That(form.Form, Is.EqualTo(RoadForm.Bridge));
        }

        [Test]
        public void SideAt_FollowsTheCurve()
        {
            RoadShape shape = TestRoads.Winding(TestRoads.Type(City));

            for (double distance = 0; distance <= shape.Length; distance += 10)
            {
                Vec3 left = RangeEditing.PointAt(shape, distance, 3);
                Vec3 right = RangeEditing.PointAt(shape, distance, -3);
                Assert.That(RangeEditing.SideAt(shape, left), Is.EqualTo(RoadSide.Left), $"{distance}");
                Assert.That(RangeEditing.SideAt(shape, right), Is.EqualTo(RoadSide.Right), $"{distance}");
            }
        }

        [TestCase("city-two-lane", true, true, false, true)]
        [TestCase("city-avenue", true, false, true, true)]
        [TestCase("rural-two-lane", false, true, false, true)]
        [TestCase("residential", false, false, false, false)]
        public void CanChange_KnowsWhatTheSectionHas(
            string type, bool sidewalk, bool center, bool lane, bool outer)
        {
            RoadSection section = TestRoads.Type(type).Ground;

            foreach (RoadSide side in new[] { RoadSide.Both, RoadSide.Left, RoadSide.Right })
            {
                Assert.That(RangeEditing.CanChange(section, RangeKind.NoKerb, side), Is.EqualTo(sidewalk));
                Assert.That(RangeEditing.CanChange(section, RangeKind.NoSidewalk, side), Is.EqualTo(sidewalk));
                Assert.That(RangeEditing.CanChange(section, RangeKind.CenterLine, side), Is.EqualTo(center));
                Assert.That(RangeEditing.CanChange(section, RangeKind.LaneLine, side), Is.EqualTo(lane));
                Assert.That(RangeEditing.CanChange(section, RangeKind.OuterLine, side), Is.EqualTo(outer));
                Assert.That(RangeEditing.CanChange(section, RangeKind.Form, side));
            }
        }

        [Test]
        public void CanChange_LooksAtTheChosenSide()
        {
            RoadSection section = TestRoads.Type(City).Ground;
            section.Bands.RemoveRange(4, 2);

            foreach (RangeKind kind in new[] { RangeKind.NoKerb, RangeKind.NoSidewalk, RangeKind.OuterLine })
            {
                Assert.That(RangeEditing.CanChange(section, kind, RoadSide.Left), $"{kind}");
                Assert.That(RangeEditing.CanChange(section, kind, RoadSide.Both), $"{kind}");
                Assert.That(RangeEditing.CanChange(section, kind, RoadSide.Right), Is.False, $"{kind}");
            }
        }

        [Test]
        public void SectionAt_FollowsTheForm()
        {
            RoadType type = TestRoads.Type(City);
            type.HasBridge = true;
            type.Bridge = type.Ground.Clone();
            RoadShape shape = TestRoads.Straight(type);
            var ranges = new[] { new RoadRange { Start = 20, End = 40, Kind = RangeKind.Form, Form = RoadForm.Bridge } };

            Assert.That(RangeEditing.SectionAt(shape, type, ranges, 30), Is.SameAs(type.Bridge));
            Assert.That(RangeEditing.SectionAt(shape, type, ranges, 50), Is.SameAs(type.Ground));
        }

        [Test]
        public void HasObjects_LooksAtTheTypeAndThenTheRanges()
        {
            RoadType type = TestRoads.Type(City);
            type.StreetTree.IsOn = true;
            type.StreetTree.Side = RoadSide.Left;
            RoadShape shape = TestRoads.Straight(type);
            var ranges = new[]
            {
                new RoadRange { Start = 20, End = 40, Kind = RangeKind.Objects, Side = RoadSide.Left },
                new RoadRange { Start = 60, End = 80, Kind = RangeKind.Objects, Side = RoadSide.Right, IsOn = true },
            };

            Assert.That(Has(10, RoadSide.Left));
            Assert.That(Has(10, RoadSide.Right), Is.False);
            Assert.That(Has(30, RoadSide.Left), Is.False);
            Assert.That(Has(70, RoadSide.Right));
            Assert.That(Has(70, RoadSide.Both), "両側にそろっている");
            Assert.That(Has(10, RoadSide.Both), Is.False, "片側にしかない");
            Assert.That(
                RangeEditing.HasObjects(shape, type, ranges, RoadObjectKind.StreetLight, 10, RoadSide.Left), Is.False);

            bool Has(double distance, RoadSide side) =>
                RangeEditing.HasObjects(shape, type, ranges, RoadObjectKind.StreetTree, distance, side);
        }

        [Test]
        public void DistanceAt_FindsWhatTheRayPointsAt()
        {
            RoadType type = TestRoads.Type(City);
            RoadShape slope = TestRoads.Shape(type, new Vec3(0, 0, 0), new Vec3(200, 20, 0));
            RoadShape hairpin = TestRoads.Shape(
                type, new Vec3(0, 0, 0), new Vec3(100, 0, 0), new Vec3(100, 0, 20), new Vec3(0, 0, 20));

            foreach (RoadShape shape in new[] { slope, hairpin, TestRoads.Winding(type) })
            {
                foreach (double offset in new[] { 0, 5.5, -5.5 })
                {
                    foreach (Vec3 toCamera in new[] { new Vec3(0, 50, 0), new Vec3(-40, 40, 25) })
                    {
                        for (double distance = 0; distance <= shape.Length; distance += 7.3)
                        {
                            Vec3 target = RangeEditing.PointAt(shape, distance, offset);
                            var ray = new Ray3(target + toCamera, new Vec3(0, 0, 0) - toCamera);

                            double found = RangeEditing.DistanceAt(shape, offset, ray);

                            // とがる角の内側では、違う距離が同じ場所になる。
                            Vec3 at = RangeEditing.PointAt(shape, found, offset);
                            Assert.That((at - target).Length, Is.LessThan(0.01), $"{distance} {offset}");
                        }
                    }
                }
            }
        }

        [TestCase(true, 12.3, 0, false, 12.5)]
        [TestCase(true, 12.3, 1, true, 12.3)]
        [TestCase(true, 33, 1, false, 33.3)]
        [TestCase(false, 99.6, 1, false, 100)]
        [TestCase(false, 140, 0, true, 100)]
        [TestCase(true, -5, 0, true, 0)]
        [TestCase(true, 50, 1, false, 39)]
        [TestCase(false, 5, 1, false, 21)]
        public void MoveTo_SnapsAndKeepsTheOrder(bool isStart, double to, double reach, bool isFree, double expected)
        {
            RoadShape shape = TestRoads.Straight(TestRoads.Type(City));
            var road = new Road();
            road.Ranges.Add(new RoadRange { Start = 20, End = 40 });
            road.Ranges.Add(new RoadRange { Start = 33.3, End = 60 });

            Assert.That(
                RangeEditing.MoveTo(shape, road, 0, isStart, to, reach, isFree), Is.EqualTo(expected).Within(1e-9));
        }

        [Test]
        public void MoveTo_OnAVeryShortRoad_KeepsTheWholeRoad()
        {
            RoadShape shape = TestRoads.Straight(TestRoads.Type(City), 0.8);
            var road = new Road();
            road.Ranges.Add(new RoadRange { Start = 0, End = 0.8 });

            Assert.That(RangeEditing.MoveTo(shape, road, 0, true, 0.5, 0, false), Is.EqualTo(0));
            Assert.That(RangeEditing.MoveTo(shape, road, 0, false, 0.3, 0, false), Is.EqualTo(0.8).Within(1e-9));
        }

        [TestCase(RoadSide.Left, 5.5)]
        [TestCase(RoadSide.Right, -5.5)]
        [TestCase(RoadSide.Both, 0)]
        public void HandlesOf_SitOnTheChosenSide(RoadSide side, double offset)
        {
            int road = _editor.AddRoad(City, new[] { new Vec3(0, 0, 0), new Vec3(100, 0, 0) }).RoadId;
            _network.FindRoad(road).Ranges.Add(new RoadRange { Start = 20, End = 140, Side = side });
            var selection = new RoadSelection();
            var index = new RoadIndex(_network, _types);
            Assert.That(RangeEditing.HandlesOf(index, selection), Is.Empty);

            selection.SelectRange(_network, road, 0);
            RangeHandle[] handles = RangeEditing.HandlesOf(index, selection).ToArray();

            Assert.That(handles.Select(handle => handle.IsStart), Is.EqualTo(new[] { true, false }));
            Assert.That(handles.All(handle => handle.RoadId == road && handle.Index == 0 && handle.Offset == offset));
            Assert.That((handles[0].Position - new Vec3(20, 0, offset)).Length, Is.LessThan(1e-9));
            Assert.That((handles[1].Position - new Vec3(100, 0, offset)).Length, Is.LessThan(1e-9));
        }
    }
}
