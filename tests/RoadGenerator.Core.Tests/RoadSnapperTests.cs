using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace RoadGenerator.Core.Tests
{
    public class RoadSnapperTests
    {
        private const string City = "city-two-lane";

        private readonly RoadTypeLibrary _types = new RoadTypeLibrary(StandardRoadTypes.All);
        private RoadNetwork _network;
        private int _road;

        /// <summary>X方向にのびる、長さ100 mの道路が1本ある。</summary>
        [SetUp]
        public void SetUp()
        {
            _network = new RoadNetwork();
            _road = Add(new Vec3(0, 0, 0), new Vec3(100, 0, 0));
        }

        [Test]
        public void RoadEnd_IsStrongest()
        {
            SnapResult snap = Snap(100.8, 0.9);

            AssertSnap(snap, SnapKind.RoadEnd, 100, 0);
            Assert.That(snap.RoadId, Is.EqualTo(_road));
            Assert.That(snap.RoadDirection.Value.X, Is.EqualTo(1).Within(1e-9));
            Assert.That(Snap(-0.5, 0).RoadDirection.Value.X, Is.EqualTo(-1).Within(1e-9));
        }

        [Test]
        public void FarFromTheEnd_DoesNotSnapToIt() =>
            Assert.That(Snap(101.4, 0).Kind, Is.Not.EqualTo(SnapKind.RoadEnd));

        [Test]
        public void SquareToTheRoad_IsPreferredToTheMiddle()
        {
            SnapResult snap = Snap(40.8, 1, (40, 50));

            AssertSnap(snap, SnapKind.RoadSquare, 40, 0);
            Assert.That(snap.RoadId, Is.EqualTo(_road));
        }

        [Test]
        public void RoadMiddle_IsOnTheCenterLine()
        {
            SnapResult snap = Snap(60.3, 4, (40, 50));

            AssertSnap(snap, SnapKind.RoadMiddle, 60.3, 0);
            Assert.That(snap.RoadId, Is.EqualTo(_road));
        }

        [Test]
        public void GuideCrossingARoad_StopsOnTheRoad()
        {
            // 前の区間をまっすぐ延ばした線が、(80, 0) で道路と交わる。
            SnapResult snap = Snap(80.5, 0.6, (60, 40), (70, 20));

            AssertSnap(snap, SnapKind.Straight, 80, 0);
            Assert.That(snap.RoadId, Is.EqualTo(_road));
        }

        [TestCase(45.3, 50.6, SnapKind.Straight, 45, 50)]
        [TestCase(20.5, 63.2, SnapKind.Square, 20, 63)]
        [TestCase(20.5, 36.8, SnapKind.Square, 20, 37)]
        public void Guides_AreMeasuredInWholeMetres(double x, double z, SnapKind kind, double atX, double atZ) =>
            AssertSnap(Snap(x, z, (0, 50), (20, 50)), kind, atX, atZ);

        [Test]
        public void Diagonal_HasAWholeLength()
        {
            SnapResult snap = Snap(30.2, 59.9, (0, 50), (20, 50));

            Assert.That(snap.Kind, Is.EqualTo(SnapKind.Diagonal));
            Assert.That((snap.Position.Plan - new Vec2(20, 50)).Length, Is.EqualTo(14).Within(1e-9));
        }

        [Test]
        public void SameLength_OnAGuide_IsPreferred()
        {
            SnapResult snap = Snap(39.6, 50.2, (0.5, 50), (20, 50));

            AssertSnap(snap, SnapKind.Straight, 39.5, 50);
            Assert.That(snap.Second, Is.EqualTo(SnapKind.SameLength));
        }

        [Test]
        public void SameLength_WorksInAnyDirection()
        {
            // 前の区間から20度の向き。どの案内線からも離れている。
            Vec2 aim = new Vec2(20, 50) + new Vec2(20.3, 0).Rotate(20 * Math.PI / 180);
            SnapResult snap = Snap(aim.X, aim.Z, (0, 50), (20, 50));

            Assert.That(snap.Kind, Is.EqualTo(SnapKind.SameLength));
            Assert.That((snap.Position.Plan - new Vec2(20, 50)).Length, Is.EqualTo(20).Within(1e-9));
        }

        [Test]
        public void TwoGuides_StopAtTheirCrossing()
        {
            SnapResult snap = Snap(150.4, 0.5, (150, 30));

            Assert.That((snap.Position - new Vec3(150, 0, 0)).Length, Is.LessThan(1e-6));
            Assert.That(new[] { snap.Kind, snap.Second },
                Is.EquivalentTo(new[] { SnapKind.ParallelSquare, SnapKind.Extension }));
            Assert.That(snap.Guides, Has.Count.EqualTo(2));
        }

        [Test]
        public void Extension_WorksBeforeTheFirstPoint() =>
            AssertSnap(Snap(130.2, 0.6), SnapKind.Extension, 130, 0);

        [Test]
        public void NearbyRoad_GivesAParallelGuide() =>
            AssertSnap(Snap(70.3, 40.5, (30, 40)), SnapKind.Parallel, 70, 40);

        [Test]
        public void StartDirection_IsUsedForTheFirstSegment()
        {
            SnapQuery query = Query(130.2, 80.3, (100, 50));
            query.StartDirection = new Vec2(1, 1).Normalized();
            SnapResult snap = RoadSnapper.Snap(Index(), query);

            Assert.That(snap.Kind, Is.EqualTo(SnapKind.Straight));
        }

        [Test]
        public void EmptyNetwork_UsesTheAxes()
        {
            _network = new RoadNetwork();

            AssertSnap(Snap(30.2, 0.5, (0, 0)), SnapKind.AxisX, 30, 0);
            AssertSnap(Snap(0.5, 30.2, (0, 0)), SnapKind.AxisZ, 0, 30);
            AssertSnap(Snap(12.3, 4.5), SnapKind.None, 12.3, 4.5);
        }

        [Test]
        public void NoSnap_KeepsTheDirectionAndRoundsTheLength()
        {
            _network = new RoadNetwork();
            SnapResult snap = Snap(30, 14, (0, 0));

            Assert.That(snap.Kind, Is.EqualTo(SnapKind.None));
            Assert.That(snap.Position.Plan.Length, Is.EqualTo(33).Within(1e-9));
            Assert.That(snap.Position.Z / snap.Position.X, Is.EqualTo(14.0 / 30).Within(1e-9));
        }

        [Test]
        public void RaisedEnd_IsFoundFromASlantedView()
        {
            _network = new RoadNetwork();
            Add(new Vec3(0, 6, 0), new Vec3(100, 6, 0));

            // 端から0.5 m外れた所を、30度の角度で見下ろす。地面に当たるのは、約10 m先。
            AssertSnap(Slanted(new Vec3(100.5, 6, 0)), SnapKind.RoadEnd, 100, 0, 6);
        }

        [Test]
        public void RaisedRoad_IsFoundInsteadOfTheRoadBelow()
        {
            int high = Add(new Vec3(40, 6, -50), new Vec3(40, 6, 50));

            SnapResult above = Snap(41, 0.5);
            AssertSnap(above, SnapKind.RoadMiddle, 40, 0.5, 6);
            Assert.That(above.RoadId, Is.EqualTo(high));

            SnapResult slanted = Slanted(new Vec3(41, 6, 20));
            AssertSnap(slanted, SnapKind.RoadMiddle, 40, 20, 6);
            Assert.That(slanted.RoadId, Is.EqualTo(high));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void EndUnderABridge_IsNotSnappedTo(bool isSlanted)
        {
            // 橋の下に、下の道路の端 (100, 0, 0) が隠れている。
            int bridge = Add(new Vec3(100, 6, -50), new Vec3(100, 6, 50));
            SnapResult snap = isSlanted ? Slanted(new Vec3(100.4, 0, 0.3)) : Snap(100.4, 0.3);

            Assert.That(snap.RoadId, Is.EqualTo(bridge));
            Assert.That(snap.Position.Y, Is.EqualTo(6).Within(1e-9));
        }

        [Test]
        public void EndAboveARoad_IsStillFound()
        {
            Add(new Vec3(40, 6, 30), new Vec3(40, 6, 2));

            // 高架の端から0.6 m外れた所。光線は、下の道路に当たる。
            AssertSnap(Snap(40, 1.4), SnapKind.RoadEnd, 40, 2, 6);
        }

        [TestCase(0)]
        [TestCase(8)]
        public void EveryPlaceOnARoad_ConnectsToIt(double height)
        {
            _network = new RoadNetwork();
            int road = Add(new Vec3(0, height, 0), new Vec3(100, height, 0));
            for (double x = 41; x < 95; x += 0.7)
            {
                for (double z = -5; z <= 5; z += 0.5)
                {
                    SnapResult snap = Snap(x, z, (2, 20), (30, 3));
                    Assert.That(snap.RoadId, Is.EqualTo(road), $"({x}, {z}) {snap.Kind}");
                    Assert.That(snap.Position.Y, Is.EqualTo(height).Within(1e-9));
                    Assert.That(snap.Position.Z, Is.Zero.Within(1e-6));
                }
            }
        }

        [Test]
        public void RoadFarAboveTheGround_IsNotSnappedFromBeside()
        {
            _network = new RoadNetwork();
            Add(new Vec3(0, 20, 0), new Vec3(100, 20, 0));

            // 地面に当たる所は道路の真下だが、画面では道路から大きく離れて見える。
            Assert.That(Slanted(new Vec3(50, 0, 0)).Kind, Is.EqualTo(SnapKind.None));
        }

        [TestCase(false, 0.5, SnapKind.RoadEnd)]
        [TestCase(false, 2, SnapKind.None)]
        [TestCase(true, 2, SnapKind.RoadEnd)]
        public void Reach_ShrinksNearTheCamera(bool isOrthographic, double gap, SnapKind expected)
        {
            _network = new RoadNetwork();
            Add(new Vec3(0, 6, 0), new Vec3(100, 6, 0));

            // カメラは端から10 m手前。地面に当たるのは約100 m先で、そこでの9画素は5 mになる。
            var ray = new Ray3(new Vec3(100 + gap, 6.6, -10), new Vec3(0, -0.6, 10));
            SnapResult snap = RoadSnapper.Snap(Index(), new SnapQuery
            {
                Ray = ray, Ground = ray.PointAt(6.6 / -ray.Direction.Y), Reach = 5, IsOrthographic = isOrthographic,
            });

            Assert.That(snap.Kind, Is.EqualTo(expected));
        }

        [Test]
        public void Height_ComesFromTheGroundOrTheRoad()
        {
            SnapQuery far = Query(50, 200);
            far.Ground = new Vec3(50, 3, 200);
            far.HeightOffset = 5;
            Assert.That(RoadSnapper.Snap(Index(), far).Position.Y, Is.EqualTo(8));

            SnapQuery onRoad = Query(50, 1);
            onRoad.HeightOffset = 5;
            Assert.That(RoadSnapper.Snap(Index(), onRoad).Position.Y, Is.Zero);
        }

        [Test]
        public void Free_IgnoresEverything()
        {
            SnapQuery query = Query(100.2, 0.3, (0, 50), (20, 50));
            query.IsFree = true;
            query.HeightOffset = 2;
            SnapResult snap = RoadSnapper.Snap(Index(), query);

            AssertSnap(snap, SnapKind.None, 100.2, 0.3, 2);
            Assert.That(snap.Guides, Is.Empty);
        }

        [TestCase(SnapKind.RoadEnd, 100.4, 0.3)]
        [TestCase(SnapKind.RoadMiddle, 45, 0.6)]
        [TestCase(SnapKind.RoadSquare, 70.3, 0.6, 70, 40)]
        [TestCase(SnapKind.Straight, 60.2, 60.4, 20, 60, 40, 60)]
        [TestCase(SnapKind.Square, 40.4, 80.2, 20, 60, 40, 60)]
        [TestCase(SnapKind.Diagonal, 50.2, 70.4, 20, 60, 40, 60)]
        [TestCase(SnapKind.Extension, 120.2, 0.4)]
        [TestCase(SnapKind.AxisX, 520.2, 500.4, 500, 500)]
        public void SnapThatIsOff_IsNotUsed(SnapKind kind, double x, double z, params double[] points)
        {
            SnapQuery query = Query(
                x, z, Enumerable.Range(0, points.Length / 2).Select(i => (points[2 * i], points[2 * i + 1])).ToArray());
            Assert.That(Kinds(RoadSnapper.Snap(Index(), query)), Has.Member(kind));

            query.Off = new[] { kind };
            Assert.That(Kinds(RoadSnapper.Snap(Index(), query)), Has.No.Member(kind));
        }

        [Test]
        public void SameLengthThatIsOff_IsNotUsed()
        {
            SnapQuery query = Query(60.2, 60.4, (20, 60), (40, 60));
            Assert.That(RoadSnapper.Snap(Index(), query).Second, Is.EqualTo(SnapKind.SameLength));

            query.Off = new[] { SnapKind.SameLength };
            SnapResult snap = RoadSnapper.Snap(Index(), query);
            Assert.That(snap.Kind, Is.EqualTo(SnapKind.Straight));
            Assert.That(snap.Second, Is.EqualTo(SnapKind.None));
        }

        [Test]
        public void EverythingOff_StaysAtTheMouse()
        {
            // 高架の上を指しても、Shiftと同じように地面の位置になる。
            Add(new Vec3(0, 6, 200), new Vec3(100, 6, 200));
            foreach ((double x, double z) in new[] { (50.3, 200.4), (100.2, 0.3), (50.3, 1.2), (30.2, 60.3) })
            {
                SnapQuery query = Query(x, z, (20, 60), (40, 60));
                query.Off = (SnapKind[])Enum.GetValues(typeof(SnapKind));
                SnapResult snap = RoadSnapper.Snap(Index(), query);

                Assert.That(snap.Kind, Is.EqualTo(SnapKind.None));
                Assert.That(snap.Position.Y, Is.Zero);
                Assert.That((snap.Position.Plan - new Vec2(x, z)).Length, Is.LessThanOrEqualTo(0.5 + 1e-9));
            }
        }

        [Test]
        public void AxesStayHidden_WhenOnlyTheOtherLinesAreOff()
        {
            SnapQuery query = Query(60.2, 500.4, (20, 480), (40, 500));
            query.Off = new[] { SnapKind.Straight, SnapKind.Square, SnapKind.Diagonal, SnapKind.SameLength };
            Assert.That(RoadSnapper.Snap(Index(), query).Kind, Is.EqualTo(SnapKind.None));
        }

        [Test]
        public void SnappedPlace_ConnectsToTheRoad()
        {
            _network = new RoadNetwork();
            int curve = Add(new Vec3(0, 0, 0), new Vec3(60, 4, 0), new Vec3(60, 8, 60));
            foreach (SnapResult snap in new[] { Snap(45, 14, (20, 40)), Snap(42, 19, (0, 60), (10, 50)) })
            {
                RoadNetwork copy = _network.Clone();
                int branch = new RoadNetworkEditor(copy, _types)
                    .AddRoad(City, new[] { snap.Position, new Vec3(-50, 0, 90) }).RoadId;
                Assert.That(copy.FindNode(copy.FindRoad(branch).StartNodeId).OnRoadId, Is.EqualTo(curve), $"{snap.Kind}");
            }
        }

        [Test]
        public void EveryResult_IsFiniteAndRepeatable()
        {
            Add(new Vec3(20, 0, -80), new Vec3(60, 5, 30), new Vec3(150, 0, 60));
            var random = new Random(3);
            for (int i = 0; i < 2000; i++)
            {
                (double X, double Z)[] points = Enumerable.Range(0, random.Next(4))
                    .Select(_ => (random.NextDouble() * 200 - 50, random.NextDouble() * 200 - 100)).ToArray();
                double x = random.NextDouble() * 200 - 50;
                double z = random.NextDouble() * 200 - 100;
                SnapResult snap = Snap(x, z, points);
                SnapResult again = Snap(x, z, points);

                Assert.That(snap.Position.IsFinite);
                Assert.That(again.Position, Is.EqualTo(snap.Position));
                Assert.That(again.Kind, Is.EqualTo(snap.Kind));
                Assert.That(snap.Guides.All(guide => Math.Abs(guide.Direction.Length - 1) < 1e-9));
                Assert.That((snap.Position.Plan - new Vec2(x, z)).Length, Is.LessThan(5.6));
            }
        }

        [Test]
        public void FourthPoint_ClosesTheLoop()
        {
            (double, double)[] points = { (0, 200), (100, 200), (100, 300) };

            AssertSnap(Snap(0.5, 200.6, points), SnapKind.RoadEnd, 0, 200);
            Assert.That(Snap(0.5, 200.6, points[0], points[1]).Kind, Is.Not.EqualTo(SnapKind.RoadEnd));

            var draft = new RoadDraft { TypeId = City };
            draft.Points.AddRange(new[]
            {
                new Vec3(0, 0, 200), new Vec3(100, 0, 200), new Vec3(100, 0, 300), Snap(0.5, 200.6, points).Position,
            });
            Road road = _network.FindRoad(
                RoadDrawing.Commit(new RoadNetworkEditor(_network, _types), draft).RoadId);
            Assert.That(road.StartNodeId, Is.EqualTo(road.EndNodeId));
        }

        [Test]
        public void DraggedLine_ReturnsToItsLine()
        {
            int road = AddBent();

            AssertSnap(Drag(road, 20, 200, 30, 200.6), SnapKind.Original, 30, 200);
        }

        [Test]
        public void DraggedCorner_SlidesAlongTheOldDirection()
        {
            int road = AddBent();

            AssertSnap(Drag(road, 50, 200, 60.4, 200.5), SnapKind.Original, 60, 200);
            AssertSnap(Drag(road, 50, 200, 50.4, 190.3), SnapKind.Original, 50, 190);
            Assert.That(Drag(road, 50, 200, 57.3, 193.4).Position, Is.EqualTo(new Vec3(57.3, 0, 193.4)));
        }

        [Test]
        public void DraggedEnd_KeepsItsDirectionInWholeMetres()
        {
            int road = AddBent();

            AssertSnap(Drag(road, 50, 250, 50.5, 270.3), SnapKind.Original, 50, 270);

            Vec3 free = Drag(road, 50, 250, 57.3, 268.8).Position;
            Assert.That((free.Plan - new Vec2(50, 200)).Length, Is.EqualTo(Math.Round(new Vec2(7.3, 68.8).Length)).Within(1e-6));
        }

        [Test]
        public void OnlyADraggedEnd_SnapsToOtherRoads()
        {
            int road = AddBent();
            SnapResult end = Drag(road, 50, 250, 100.8, 0.3);

            AssertSnap(end, SnapKind.RoadEnd, 100, 0);
            Assert.That(end.RoadId, Is.EqualTo(_road));
            Assert.That(Drag(road, 50, 250, 60.3, 3).RoadId, Is.EqualTo(_road));
            Assert.That(Drag(road, 50, 200, 100.8, 0.3).Kind, Is.Not.EqualTo(SnapKind.RoadEnd));
            Assert.That(Drag(road, 50, 200, 60.3, 3).RoadId, Is.EqualTo(0));
        }

        [Test]
        public void DraggedEnd_IgnoresItsOwnRoadsButClosesALoop()
        {
            int road = Add(new Vec3(0, 0, 200), new Vec3(100, 0, 200), new Vec3(100, 0, 300), new Vec3(0, 0, 300));
            Add(new Vec3(50, 0, 200), new Vec3(50, 0, 150));

            Assert.That(Drag(road, 0, 300, 0.4, 300.3).Kind, Is.Not.EqualTo(SnapKind.RoadEnd), "元の場所");
            Assert.That(Drag(road, 0, 300, 30, 202).RoadId, Is.EqualTo(0), "自分の途中");
            Assert.That(Drag(road, 0, 300, 50, 151).RoadId, Is.EqualTo(0), "付いてくる枝道");
            AssertSnap(Drag(road, 0, 300, 0.5, 200.6), SnapKind.RoadEnd, 0, 200);
        }

        [Test]
        public void DraggedPoint_ObeysTheSwitches()
        {
            int road = AddBent();
            var index = new RoadIndex(_network, _types);
            RoadGrip grip = Grip(index, 20, 200);
            SnapQuery query = Query(30, 200.6);

            query.Off = new[] { SnapKind.Original };
            Assert.That(RoadSnapper.SnapDragged(index, query, grip).Kind, Is.Not.EqualTo(SnapKind.Original));
            query.Off = Array.Empty<SnapKind>();
            query.IsFree = true;
            Assert.That(RoadSnapper.SnapDragged(index, query, grip).Kind, Is.EqualTo(SnapKind.None));
            Assert.That(road, Is.Not.Zero);
        }

        [Test]
        public void DraggedAttachedEnd_DoesNotSnapToAnotherRoad()
        {
            Add(new Vec3(0, 0, 200), new Vec3(100, 0, 200));
            int branch = Add(new Vec3(50, 0, 200), new Vec3(50, 0, 240));
            Add(new Vec3(0, 0, 300), new Vec3(100, 0, 300));

            // すでに付いている端は、離すまでほかの道路につながらない。
            AssertSnap(Drag(branch, 50, 200, 0.5, 300.5), SnapKind.None, 0.5, 300.5);
        }

        /// <summary>(50,200) で左へ直角に曲がる道路。</summary>
        private int AddBent()
        {
            int road = Add(new Vec3(0, 0, 200), new Vec3(50, 0, 200), new Vec3(50, 0, 250));
            new RoadNetworkEditor(_network, _types).SetCorner(road, 0, new RoadCorner
            {
                Position = new Vec3(50, 0, 200), Mode = CornerMode.Fixed, Radius = 20,
            });
            return road;
        }

        private static RoadGrip Grip(RoadIndex index, double x, double z) =>
            RoadGripFinder.Find(index, Query(x, z), new RoadSelection());

        private SnapResult Drag(int road, double fromX, double fromZ, double x, double z)
        {
            RoadIndex index = Index();
            RoadGrip grip = Grip(index, fromX, fromZ);
            Assert.That(grip.RoadId, Is.EqualTo(road));
            return RoadSnapper.SnapDragged(index, Query(x, z), grip);
        }

        private static SnapKind[] Kinds(SnapResult snap) => new[] { snap.Kind, snap.Second };

        private static void AssertSnap(SnapResult snap, SnapKind kind, double x, double z, double y = 0)
        {
            Assert.That(snap.Kind, Is.EqualTo(kind));
            Assert.That((snap.Position - new Vec3(x, y, z)).Length, Is.LessThan(1e-6), snap.Position.ToString());
        }

        private RoadIndex Index() => new RoadIndex(_network, _types);

        private int Add(params Vec3[] points) => new RoadNetworkEditor(_network, _types).AddRoad(City, points).RoadId;

        /// <summary>真上から指す。</summary>
        private static SnapQuery Query(double x, double z, params (double X, double Z)[] points) => new SnapQuery
        {
            Ray = new Ray3(new Vec3(x, 100, z), new Vec3(0, -1, 0)),
            Ground = new Vec3(x, 0, z),
            Reach = 1,
            Points = points.Select(point => new Vec3(point.X, 0, point.Z)).ToArray(),
        };

        private SnapResult Snap(double x, double z, params (double X, double Z)[] points) =>
            RoadSnapper.Snap(Index(), Query(x, z, points));

        /// <summary>30度の角度で見下ろして、ある位置を指す。</summary>
        private SnapResult Slanted(Vec3 target)
        {
            var direction = new Vec3(0, -0.5, Math.Sqrt(0.75));
            Vec3 origin = target - new Vec3(0, direction.Y * 60, direction.Z * 60);
            var ray = new Ray3(origin, direction);
            return RoadSnapper.Snap(Index(), new SnapQuery
            {
                Ray = ray, Ground = ray.PointAt(origin.Y / 0.5), Reach = 1, Points = Array.Empty<Vec3>(),
            });
        }
    }
}
