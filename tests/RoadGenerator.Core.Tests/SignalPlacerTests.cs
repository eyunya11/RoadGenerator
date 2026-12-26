using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace RoadGenerator.Core.Tests
{
    /// <summary>信号の柱、灯器、押しボタンの置き場所。</summary>
    public class SignalPlacerTests : SignalFixture
    {
        private const double PostDistance = 0.65;

        private static readonly JunctionObjectKind[] CarKinds =
        {
            JunctionObjectKind.CarSignal, JunctionObjectKind.CarSignalVertical,
            JunctionObjectKind.OldCarSignal, JunctionObjectKind.OldCarSignalVertical,
        };

        private static readonly JunctionObjectKind[] WalkKinds =
        {
            JunctionObjectKind.WalkSignal, JunctionObjectKind.OldWalkSignal,
        };

        private static readonly JunctionObjectKind[] PostKinds =
        {
            JunctionObjectKind.TallPost, JunctionObjectKind.ShortPost,
        };

        [Test]
        public void CityCross_HasFourOfEachPost()
        {
            AddThrough(City, 90);
            AddThrough(City, 0);
            Junction junction = Signal();
            IReadOnlyList<JunctionObject> placed = Place(junction);

            Assert.That(placed.Count(item => item.Kind == JunctionObjectKind.TallPost), Is.EqualTo(4));
            Assert.That(placed.Count(item => item.Kind == JunctionObjectKind.ShortPost), Is.EqualTo(4));
            Assert.That(Cars(placed).Select(item => item.Mouth), Is.EquivalentTo(new[] { 0, 1, 2, 3 }));
            Assert.That(Walks(placed).Select(item => item.Mouth), Is.EquivalentTo(new[] { 0, 0, 1, 1, 2, 2, 3, 3 }));
            Assert.That(Posts(placed).Select(item => item.Mouth), Is.All.EqualTo(-1));
            Assert.That(placed, Has.Count.EqualTo(20));
            AssertPlaced(junction, "");

            foreach (JunctionObject car in Cars(placed))
            {
                // 向かいの口の横断歩道の、外側の端の0.3 m先。運転席から見て左。角の丸みが少し残っている。
                JunctionMouth far = junction.Mouths[(car.Mouth + 2) % 4];
                Vec2 travel = Entering(far) * -1;
                double crosswalk = far.Layout.CrosswalkWidth
                    + (far.Layout.CrosswalkStartAt(0) - 100) * (far.LeavesForward ? 1 : -1);
                Assert.That(Vec2.Dot(car.Position.Plan, travel), Is.EqualTo(crosswalk + 0.3).Within(0.2));
                Assert.That(Vec2.Dot(car.Position.Plan, travel.Left()), Is.EqualTo(3.5 + PostDistance).Within(0.2));
                Assert.That((car.Facing - Towards(car, StopLineOf(junction, car.Mouth))).Length, Is.LessThan(1e-6));
            }

            foreach (IGrouping<int, JunctionObject> pair in Walks(placed).GroupBy(item => item.Mouth))
            {
                JunctionObject[] both = pair.ToArray();
                Assert.That((both[0].Facing + both[1].Facing).Length, Is.LessThan(1e-9));
                Assert.That((both[0].Facing - Towards(both[0], both[1].Position.Plan)).Length, Is.LessThan(1e-9));
                JunctionMouth mouth = junction.Mouths[pair.Key];
                Assert.That(Math.Abs(Vec2.Dot(both[0].Facing, Entering(mouth))), Is.LessThan(0.1), "道路を渡る向き");
            }
        }

        [Test]
        public void Fork_PutsTheSignalBeyondTheMainRoad([Values(City, Residential)] string side)
        {
            int main = AddThrough(City, 90);
            int branch = AddFrom(side, 0);
            Junction junction = Signal();
            int mouth = MouthsOn(junction, branch).Single();
            JunctionObject car = Cars(Place(junction)).Single(item => item.Mouth == mouth);

            // 枝道は北から。主の向こう側の縁は、南へ3.5 m。
            Assert.That(car.Position.Z, Is.EqualTo(-3.5 - PostDistance).Within(0.01));
            (double left, double right) = junction.Mouths[mouth].Layout.EntryLanes[0];
            Assert.That(car.Position.X, Is.EqualTo(-Math.Min(left, right)).Within(1));
            Assert.That(MouthsOn(junction, main), Has.Length.EqualTo(2));
            AssertPlaced(junction, "");
        }

        [Test]
        public void SlantedCrossings_KeepPostsOffTheRoads([Values(60, 75, 120)] double degrees)
        {
            foreach (string main in new[] { City, Avenue, Rural })
            {
                foreach (string side in new[] { City, Avenue, Residential })
                {
                    Use(new RoadNetwork());
                    AddThrough(main, 90);
                    AddThrough(side, 90 + degrees);
                    AssertPlaced(Signal(), $"{main} {side}");
                }
            }
        }

        [Test]
        public void FiveEnds_KeepPostsOffTheRoads()
        {
            AddEnds((City, 0), (Avenue, 72), (City, 144), (City, 216), (Avenue, 288));
            AssertPlaced(Signal(), "");
        }

        [Test]
        public void NearForks_KeepPostsOffTheRoads([Values(0, 180)] double degrees, [Values(12, 18)] double distance)
        {
            AddThrough(City, 90);
            Add(City, (0, 0, 0), (0, 0, 100));
            Vec2 end = new Vec2(0, 100).Rotate(degrees * Math.PI / 180);
            Add(City, (distance, 0, 0), (distance + end.X, 0, end.Z));
            Junction junction = Signal();
            Assert.That(junction.Mouths, Has.Count.EqualTo(4));
            AssertPlaced(junction, "");
        }

        [Test]
        public void RandomEnds_KeepPostsOffTheRoads([Range(0, 5)] int part)
        {
            var random = new Random(700 + part);
            string[] types = { City, Avenue, Rural, Residential, Narrow, OneWay };
            for (int i = 0; i < 30; i++)
            {
                Use(new RoadNetwork());
                var degrees = new List<double>();
                int count = random.Next(3, 6);
                while (degrees.Count < count)
                {
                    double next = random.NextDouble() * 360;
                    if (degrees.All(other => Math.Abs(Math.IEEERemainder(next - other, 360)) >= 45))
                    {
                        degrees.Add(next);
                    }
                }

                (string, double)[] ends = degrees.Select(d => (types[random.Next(types.Length)], d)).ToArray();
                AddEnds(ends);
                AssertPlaced(Signal(), $"{part}-{i} {string.Join(" ", ends)}");
            }
        }

        [Test]
        public void WithoutACrosswalk_ThePostIsAtTheMouth()
        {
            AddThrough(City, 90);
            int side = AddThrough(City, 0);
            Junction junction = Signal();
            int mouth = MouthsOn(junction, side)[0];
            Assert.That(Editor.SetMouths(new[]
            {
                (junction.Mouths[mouth].PlaceId, new MouthEdit
                {
                    RoadId = side, LeavesForward = junction.Mouths[mouth].LeavesForward,
                    Crosswalk = EquipmentChoice.Off,
                }),
            }).Success);
            junction = FindOne();
            IReadOnlyList<JunctionObject> placed = Place(junction);

            Assert.That(Walks(placed).Any(item => item.Mouth == mouth), Is.False);
            JunctionObject car = Cars(placed).Single(item => item.Mouth == (mouth + 2) % 4);
            Assert.That(
                Math.Abs(car.Position.Z), Is.EqualTo(FromOrigin(junction.Mouths[mouth])).Within(0.01));
            Assert.That(Posts(placed).Count(), Is.EqualTo(7));
        }

        [Test]
        public void OutgoingMouth_HasNoCarSignal()
        {
            AddThrough(City, 90);
            int branch = AddFrom(OneWay, 0);
            Junction junction = Signal();
            int outlet = MouthsOn(junction, branch).Single();

            Assert.That(Cars(Place(junction)).Select(item => item.Mouth), Has.No.Member(outlet));
            Assert.That(Cars(Place(junction)).Count(), Is.EqualTo(2));
        }

        [Test]
        public void Style_ChangesTheKind_AndTheShape()
        {
            AddThrough(City, 90);
            AddThrough(City, 0);
            Junction before = Signal(new SignalEdit { Age = SignalAge.New });
            Assert.That(Cars(Place(before)).Select(item => item.Kind), Is.All.EqualTo(JunctionObjectKind.CarSignal));

            Junction seconds = Signal(new SignalEdit { Age = SignalAge.New, MainGreen = 50 });
            Assert.That(before.HasSameShape(seconds));

            Junction vertical = Signal(new SignalEdit { Age = SignalAge.New, Style = SignalStyle.Vertical });
            Assert.That(before.HasSameShape(vertical), Is.False);
            Assert.That(
                Cars(Place(vertical)).Select(item => item.Kind), Is.All.EqualTo(JunctionObjectKind.CarSignalVertical));

            Junction old = Signal(new SignalEdit { Age = SignalAge.Old, Style = SignalStyle.Vertical });
            Assert.That(vertical.HasSameShape(old), Is.False);
            IReadOnlyList<JunctionObject> placed = JunctionObjects.Place(
                old, MeshQuality.Realistic, StopSignStyle.Mixed, SignalAge.New);
            Assert.That(
                Cars(placed).Select(item => item.Kind), Is.All.EqualTo(JunctionObjectKind.OldCarSignalVertical));
            Assert.That(Walks(placed).Select(item => item.Kind), Is.All.EqualTo(JunctionObjectKind.OldWalkSignal));
        }

        [Test]
        public void MixedAges_AreAFifthOld_WithoutAPattern()
        {
            // 横断歩道の番号は続くので、番号からの決まり方を数で調べられる。
            RoadType type = Types.Find(City);
            int road = Add(City, (0, 0, 0), (20500, 0, 0));
            for (int i = 1; i <= 1000; i++)
            {
                Assert.That(Editor.AddCrosswalk(road, i * 20).Success);
                Assert.That(Editor.SetCrosswalkButton(Network.Crosswalks[i - 1].Id, true).Success);
            }

            FindAll();
            bool[] isOld = Index.ExtrasOf(road).Crosswalks.OrderBy(crosswalk => crosswalk.Id)
                .Select(crosswalk => IsOld(crosswalk, SignalAge.Auto)).ToArray();

            Assert.That(isOld, Has.Length.EqualTo(1000));
            Assert.That(isOld.Count(old => old), Is.InRange(150, 250));
            Assert.That(
                Enumerable.Range(1, 999).Count(i => isOld[i] && isOld[i - 1]), Is.InRange(20, 65), "続けて古い所");
            PlacedCrosswalk first = Index.ExtrasOf(road).Crosswalks[0];
            Assert.That(IsOld(first, SignalAge.Old));
            Assert.That(IsOld(first, SignalAge.New), Is.False);

            bool IsOld(PlacedCrosswalk crosswalk, SignalAge ages)
            {
                bool[] old = JunctionObjects.PlaceAt(
                    crosswalk, Index.Shape(road), type, Road(road).Ranges, MeshQuality.Realistic, ages)
                    .Where(item => CarKinds.Concat(WalkKinds).Contains(item.Kind))
                    .Select(item => item.Kind == JunctionObjectKind.OldCarSignal
                        || item.Kind == JunctionObjectKind.OldWalkSignal).Distinct().ToArray();
                Assert.That(old, Has.Length.EqualTo(1));
                return old[0];
            }
        }

        [TestCase(SignalAge.Auto)]
        [TestCase(SignalAge.New)]
        [TestCase(SignalAge.Old)]
        public void AutomaticAge_IsWhatIsPlaced(SignalAge ages)
        {
            for (int id = 1; id < 30; id++)
            {
                Use(new RoadNetwork { NextId = id });
                AddThrough(City, 90);
                AddThrough(City, 0);
                Junction junction = Signal();
                bool isOld = JunctionObjects.Place(junction, MeshQuality.Realistic, ages: ages)
                    .Any(item => item.Kind == JunctionObjectKind.OldCarSignal);
                Assert.That(
                    JunctionObjects.AutomaticAge(junction, ages), Is.EqualTo(isOld ? SignalAge.Old : SignalAge.New));
            }
        }

        [Test]
        public void MixedAges_DoNotFollowTheStopSigns()
        {
            Add(City, (0, 0, 0), (6050, 0, 0));
            for (int i = 1; i <= 120; i++)
            {
                Add(Residential, (i * 50, 0, -40), (i * 50, 0, 40));
            }

            (bool IsEnglish, bool IsOld)[] kinds = FindAll().Select(junction =>
            {
                bool isEnglish = Place(junction)[0].Kind == JunctionObjectKind.StopSignEnglish;
                Assert.That(Editor.SetJunctionControl(junction.Id, JunctionControl.Signal).Success);
                return (junction.Id, isEnglish);
            }).ToArray().Join(FindAll(), item => item.Id, junction => junction.Id, (item, junction) =>
            {
                bool[] old = Cars(Place(junction))
                    .Select(car => car.Kind == JunctionObjectKind.OldCarSignal).Distinct().ToArray();
                Assert.That(old, Has.Length.EqualTo(1), "1つの交差点の中では混ざらない");
                return (item.isEnglish, old[0]);
            }).ToArray();

            Assert.That(kinds, Has.Length.EqualTo(120));
            foreach (bool isEnglish in new[] { true, false })
            {
                (bool, bool IsOld)[] same = kinds.Where(item => item.IsEnglish == isEnglish).ToArray();
                Assert.That((double)same.Count(item => item.IsOld) / same.Length, Is.InRange(0.05, 0.4));
            }
        }

        [Test]
        public void OnASlope_PostsStandOnTheSidewalk([Values(0, 5)] double climb)
        {
            Add(City, (-100, -climb, 0), (100, climb, 0));
            Add(City, (0, climb * 0.8, -100), (0, -climb * 0.8, 100));
            Junction junction = Signal();
            MeshAssert.Triangle[] ground = GroundOf(JunctionMeshBuilder.Build(Index, junction, MeshQuality.Realistic));
            foreach (JunctionObject post in Posts(Place(junction)))
            {
                double? height = HeightOf(ground, post.Position - junction.Position);
                Assert.That(height, Is.Not.Null);
                Assert.That(post.Position.Y - junction.Position.Y, Is.EqualTo(height.Value).Within(0.001));
            }
        }

        [TestCase(City, 2, 2, 0)]
        [TestCase(OneWay, 1, 1, 1)]
        public void PushButtonCrosswalk_HasItsSignals(string type, int cars, int tall, int low)
        {
            int road = Add(type, (0, 0, 0), (0, 3, 60), (30, 6, 120));
            Assert.That(Editor.AddCrosswalk(road, 20).Success);
            int id = Network.Crosswalks[0].Id;
            Assert.That(PlaceAt(road), Is.Empty, "押しボタンなし");

            RoadExtras before = Index.ExtrasOf(road);
            Assert.That(Editor.SetCrosswalkButton(id, true).Success);
            IReadOnlyList<JunctionObject> placed = PlaceAt(road);
            Assert.That(before.Equals(Index.ExtrasOf(road)), Is.False);

            Assert.That(Cars(placed).Count(), Is.EqualTo(cars));
            Assert.That(Walks(placed).Count(), Is.EqualTo(2));
            Assert.That(placed.Count(item => item.Kind == JunctionObjectKind.PushButton), Is.EqualTo(2));
            Assert.That(placed.Count(item => item.Kind == JunctionObjectKind.TallPost), Is.EqualTo(tall));
            Assert.That(placed.Count(item => item.Kind == JunctionObjectKind.ShortPost), Is.EqualTo(low));
            Assert.That(Cars(placed).Concat(Walks(placed)).Select(item => item.Mouth), Is.All.Zero);

            PlacedCrosswalk crosswalk = Index.ExtrasOf(road).Crosswalks[0];
            JunctionObject forward = Cars(placed).Single(item => item.Facing.Z < 0);
            (double distance, double gap) = NearestOn(road, forward.Position.Plan);
            Assert.That(distance, Is.EqualTo(crosswalk.End + 0.3).Within(1e-4));
            Assert.That(gap, Is.EqualTo(MainHalf(road) + PostDistance).Within(1e-4));
            Assert.That(forward.Position.X, Is.Negative);
            JunctionObject button = placed.Single(
                item => item.Kind == JunctionObjectKind.PushButton && item.Position.X < 0);
            Assert.That(
                (button.Facing + Index.Shape(road).PointAt(crosswalk.End).Direction).Length, Is.LessThan(1e-6));

            MeshAssert.Triangle[] ground = GroundOf(RoadMeshBuilder.Build(
                Index.Shape(road), Types.Find(type), Road(road).Ranges, MeshQuality.Realistic, Index.ExtrasOf(road)));
            Vec3 origin = Index.Shape(road).PointAt(0).Position;
            foreach (JunctionObject post in Posts(placed))
            {
                Assert.That(
                    post.Position.Y - origin.Y,
                    Is.EqualTo(HeightOf(ground, post.Position - origin)).Within(0.001));
            }
        }

        [Test]
        public void HiddenCrosswalk_AndNoObjects_HaveNothing()
        {
            int road = AddThrough(City, 90);
            Assert.That(Editor.AddCrosswalk(road, 80).Success);
            Assert.That(Editor.SetCrosswalkButton(Network.Crosswalks[0].Id, true).Success);
            Assert.That(PlaceAt(road), Is.Not.Empty);
            Assert.That(PlaceAt(road, new MeshQuality { Objects = false }), Is.Empty);

            Add(City, (-18, 0, -100), (-18, 0, 100));
            FindAll();
            Assert.That(Index.ExtrasOf(road).Crosswalks[0].IsVisible, Is.False);
            Assert.That(PlaceAt(road), Is.Empty);
            Assert.That(JunctionObjects.Place(Signal(), new MeshQuality { Objects = false }), Is.Empty);
        }

        [Test]
        public void TreesAndLights_KeepAway()
        {
            RoadType avenue = Types.Find(Avenue).Clone();
            foreach (RoadObjectRow row in new[] { avenue.StreetTree, avenue.StreetLight })
            {
                row.IsOn = true;
                row.Spacing = 5;
            }

            Types = new RoadTypeLibrary(new[] { avenue }.Concat(StandardRoadTypes.All.Where(type => type.Id != Avenue))
                .ToArray());
            Use(new RoadNetwork());
            int road = AddThrough(Avenue, 90);
            AddThrough(Avenue, 0);
            Assert.That(Editor.AddCrosswalk(road, 40).Success);
            Assert.That(Editor.SetCrosswalkButton(Network.Crosswalks[0].Id, true).Success);
            Junction junction = Signal();
            Vec3[] posts = Posts(Place(junction)).Concat(Posts(PlaceAt(road))).Select(post => post.Position).ToArray();
            Assert.That(posts, Has.Length.EqualTo(10));

            foreach (int id in Network.Roads.Select(item => item.Id))
            {
                IReadOnlyList<PlacedObject> objects = RoadObjectPlacer.Place(
                    Index.Shape(id), avenue, Road(id).Ranges, MeshQuality.Realistic, Index.ExtrasOf(id));
                Assert.That(objects, Is.Not.Empty);
                Assert.That(objects.Min(item => posts.Min(post => (post - item.Position).Length)), Is.GreaterThan(1));
            }
        }

        private static IReadOnlyList<JunctionObject> Place(Junction junction) =>
            JunctionObjects.Place(junction, MeshQuality.Realistic);

        private IReadOnlyList<JunctionObject> PlaceAt(int road, MeshQuality quality = null)
        {
            FindAll();
            return JunctionObjects.PlaceAt(
                Index.ExtrasOf(road).Crosswalks.Single(), Index.Shape(road), Types.Find(Road(road).TypeId),
                Road(road).Ranges, quality ?? MeshQuality.Realistic);
        }

        private static IEnumerable<JunctionObject> Cars(IEnumerable<JunctionObject> placed) =>
            placed.Where(item => CarKinds.Contains(item.Kind));

        private static IEnumerable<JunctionObject> Walks(IEnumerable<JunctionObject> placed) =>
            placed.Where(item => WalkKinds.Contains(item.Kind));

        private static IEnumerable<JunctionObject> Posts(IEnumerable<JunctionObject> placed) =>
            placed.Where(item => PostKinds.Contains(item.Kind));

        /// <summary>柱が車道から離れ、灯器が柱に付き、車用が運転席から見えるか。</summary>
        private void AssertPlaced(Junction junction, string name)
        {
            IReadOnlyList<JunctionObject> placed = Place(junction);
            Vec3[] posts = Posts(placed).Select(post => post.Position).ToArray();
            MeshAssert.Triangle[] asphalt = MeshAssert.Triangles(
                    JunctionMeshBuilder.Build(Index, junction, MeshQuality.Realistic))
                .Where(triangle => triangle.Surface == SurfaceKind.Asphalt).ToArray();
            for (int i = 0; i < posts.Length; i++)
            {
                Vec3 post = posts[i];
                Assert.That(
                    posts.Skip(i + 1).Select(other => (other - post).Length), Is.All.GreaterThan(0.5),
                    $"{name}: 柱が重なる");
                for (int step = 0; step < 16; step++)
                {
                    Vec2 near = new Vec2(0.5, 0).Rotate(step * Math.PI / 8);
                    Assert.That(
                        HeightOf(asphalt, post - junction.Position + new Vec3(near, 0)), Is.Null,
                        $"{name}: {post} が車道に近い");
                }

                foreach (int road in junction.Mouths.Select(mouth => mouth.RoadId).Distinct())
                {
                    // 交差点の外の車道。
                    (double distance, double gap) = NearestOn(road, post.Plan);
                    Assert.That(
                        junction.Gaps.Any(item => item.RoadId == road
                            && distance >= item.Gap.Start && distance <= item.Gap.End)
                        || gap > MainHalf(road) + 0.5, $"{name}: {post} が道路 {road} に近い");
                }
            }

            foreach (JunctionObject item in Cars(placed).Concat(Walks(placed)))
            {
                Assert.That(posts, Has.Some.Matches<Vec3>(post => (post - item.Position).Length < 1e-9));
            }

            Assert.That(
                Cars(placed).Select(car => car.Mouth), Is.EquivalentTo(Enumerable.Range(0, junction.Mouths.Count)
                    .Where(i => junction.Mouths[i].Layout.EntryLanes.Count > 0)));
            foreach (JunctionObject car in Cars(placed))
            {
                Vec2 stop = StopLineOf(junction, car.Mouth);
                Vec2 sight = (car.Position.Plan - stop).Normalized();
                Assert.That(
                    Vec2.Dot(sight, Entering(junction.Mouths[car.Mouth])), Is.GreaterThan(0.5),
                    $"{name}: 口 {car.Mouth} の車用が、左右60度の外");
                Assert.That(Vec2.Dot(sight, car.Facing), Is.LessThan(-0.99), $"{name}: 口 {car.Mouth} の向き");
            }
        }

        private double MainHalf(int road) => Types.Find(Road(road).TypeId).Ground.Bands
            .Where(band => band.Kind != BandKind.Sidewalk).Sum(band => band.Width) / 2;

        private (double Distance, double Gap) NearestOn(int road, Vec2 position)
        {
            var nearest = Index.Shape(road).Plan.Nearest(position);
            return (nearest.Distance, nearest.Gap);
        }

        private Vec2 StopLineOf(Junction junction, int mouth)
        {
            MouthLayout layout = junction.Mouths[mouth].Layout;
            RoadPoint point = Index.Shape(junction.Mouths[mouth].RoadId).PointAt(layout.StopLineStart);
            double middle = (layout.EntryLanes.Max(lane => lane.Left) + layout.EntryLanes.Min(lane => lane.Right)) / 2;
            return point.Position.Plan + point.Direction.Left() * middle;
        }

        private Vec2 Entering(JunctionMouth mouth) =>
            Index.Shape(mouth.RoadId).PointAt(mouth.Distance).Direction * (mouth.LeavesForward ? -1 : 1);

        private static Vec2 Towards(JunctionObject item, Vec2 target) => (target - item.Position.Plan).Normalized();

        private static MeshAssert.Triangle[] GroundOf(RoadMesh mesh) =>
            MeshAssert.Triangles(mesh).Where(triangle => triangle.Normal.Y > 1e-6).ToArray();

        /// <summary>いちばん上の面の高さ。なければ null。</summary>
        private static double? HeightOf(IEnumerable<MeshAssert.Triangle> triangles, Vec3 point)
        {
            double? highest = null;
            foreach (MeshAssert.Triangle triangle in triangles)
            {
                Vec3 a = triangle.Points[0];
                Vec3 ab = triangle.Points[1] - a;
                Vec3 ac = triangle.Points[2] - a;
                double area = Vec2.Cross(ab.Plan, ac.Plan);
                double u = Vec2.Cross((point - a).Plan, ac.Plan) / area;
                double v = Vec2.Cross(ab.Plan, (point - a).Plan) / area;
                if (Math.Abs(area) > 1e-9 && u >= -1e-6 && v >= -1e-6 && u + v <= 1 + 1e-6)
                {
                    highest = Math.Max(highest ?? double.MinValue, a.Y + u * ab.Y + v * ac.Y);
                }
            }

            return highest;
        }
    }
}
