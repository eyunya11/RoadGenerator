using System;
using System.Linq;
using NUnit.Framework;

namespace RoadGenerator.Core.Tests
{
    public class RoadGripFinderTests
    {
        private const string City = "city-two-lane";

        private readonly RoadTypeLibrary _types = new RoadTypeLibrary(StandardRoadTypes.All);
        private RoadNetwork _network;
        private RoadNetworkEditor _editor;
        private RoadSelection _selection;
        private int _road;

        /// <summary>(50,0) で左へ直角に曲がる道路が1本ある。</summary>
        [SetUp]
        public void SetUp()
        {
            _network = new RoadNetwork();
            _editor = new RoadNetworkEditor(_network, _types);
            _selection = new RoadSelection();
            _road = Add(new Vec3(0, 0, 0), new Vec3(50, 0, 0), new Vec3(50, 0, 50));
            _editor.SetCorner(_road, 0, new RoadCorner
            {
                Position = new Vec3(50, 0, 0), Mode = CornerMode.Fixed, Radius = 20,
            });
        }

        [Test]
        public void MovedHandle_StaysOnItsLine()
        {
            RoadPointId corner = RoadPointId.Corner(_road, 0);
            RoadEditing.BeginFree(_editor, corner);
            _selection.Select(_network, corner);
            RoadGrip start = Find(30, 0);
            Assert.That(start.Kind, Is.EqualTo(GripKind.FreeStart));

            EditPreview preview = RoadEditing.Preview(
                _network, _types, editor => RoadEditing.Drag(editor, start, _selection, new Vec3(20, 0, -25), true));
            RoadGrip[] moved = RoadGripFinder.GripsOf(preview, start).ToArray();

            Assert.That(moved.Select(grip => grip.Kind), Is.EqualTo(new[]
            {
                GripKind.End, GripKind.Corner, GripKind.End,
                GripKind.FreeStart, GripKind.FreeStartHandle, GripKind.FreeEndHandle, GripKind.FreeEnd,
            }));
            Assert.That((moved[3].Position - new Vec3(20, 0, 0)).Length, Is.LessThan(1e-6));
        }

        [Test]
        public void End_IsTheSharedNode()
        {
            RoadGrip grip = Find(0.5, 0.5);

            Assert.That(grip.Kind, Is.EqualTo(GripKind.End));
            Assert.That(grip.Point, Is.EqualTo(RoadPointId.Node(_network.FindRoad(_road).StartNodeId)));
            Assert.That(grip.RoadId, Is.EqualTo(_road));
        }

        [Test]
        public void Corner_IsFoundAwayFromTheSurface()
        {
            RoadGrip grip = Find(50.6, -0.6);

            Assert.That(grip.Kind, Is.EqualTo(GripKind.Corner));
            Assert.That(grip.Point, Is.EqualTo(RoadPointId.Corner(_road, 0)));
            Assert.That(grip.Position, Is.EqualTo(new Vec3(50, 0, 0)));
        }

        [TestCase(20, 1, 0, 20, 0)]
        [TestCase(51, 45, 1, 50, 45)]
        public void Line_KnowsWhereTheCornerGoes(double x, double z, int index, double lineX, double lineZ)
        {
            RoadGrip grip = Find(x, z);

            Assert.That(grip.Kind, Is.EqualTo(GripKind.Line));
            Assert.That(grip.CornerIndex, Is.EqualTo(index));
            Assert.That((grip.Position - new Vec3(lineX, 0, lineZ)).Length, Is.LessThan(1e-6));
        }

        [Test]
        public void Curve_BelongsToItsCorner()
        {
            double middle = 20 * (1 - Math.Sqrt(0.5));
            RoadGrip grip = Find(50 - middle, middle);

            Assert.That(grip.Kind, Is.EqualTo(GripKind.Curve));
            Assert.That(grip.Point, Is.EqualTo(RoadPointId.Corner(_road, 0)));
        }

        [Test]
        public void AwayFromRoads_FindsNothing() => Assert.That(Find(20, 30), Is.Null);

        [Test]
        public void SharedEnd_BelongsToTheRoadUnderTheMouse()
        {
            int other = _editor.AddRoad("rural-two-lane", new[] { new Vec3(50, 0, 50), new Vec3(100, 0, 50) }).RoadId;

            Assert.That(Find(50, 49.3).RoadId, Is.EqualTo(_road));
            Assert.That(Find(50.7, 50).RoadId, Is.EqualTo(other));
        }

        [Test]
        public void DetachedEnd_IsFoundWhileSelected()
        {
            int other = _editor.AddRoad("rural-two-lane", new[] { new Vec3(50, 0, 50), new Vec3(100, 0, 50) }).RoadId;
            int shared = _network.FindRoad(other).StartNodeId;
            _editor.Detach(shared, other);
            int detached = _network.FindRoad(other).StartNodeId;
            Assert.That(detached, Is.Not.EqualTo(shared));

            foreach (int node in new[] { shared, detached })
            {
                _selection.Select(_network, RoadPointId.Node(node));
                Assert.That(Find(50, 50).Point, Is.EqualTo(RoadPointId.Node(node)));
            }
        }

        [Test]
        public void PointUnderABridge_IsHidden()
        {
            int bridge = Add(new Vec3(0, 6, -40), new Vec3(0, 6, 40));

            RoadGrip above = Find(0, 0);
            Assert.That(above.Kind, Is.EqualTo(GripKind.Line));
            Assert.That(above.RoadId, Is.EqualTo(bridge));
            Assert.That(above.Position.Y, Is.EqualTo(6).Within(1e-6));

            // 横から、橋の下をのぞく。
            var from = new Vec3(30, 5, 0);
            RoadGrip below = RoadGripFinder.Find(new RoadIndex(_network, _types), new SnapQuery
            {
                Ray = new Ray3(from, new Vec3(0, 0, 0) - from), Ground = new Vec3(0, 0, 0), Reach = 1,
            }, _selection);
            Assert.That(below.Kind, Is.EqualTo(GripKind.End));
        }

        [Test]
        public void RoadUnderAHill_IsNotFound()
        {
            var query = Query(20, 0);
            query.Ground = new Vec3(20, 10, 0);
            Assert.That(RoadGripFinder.Find(new RoadIndex(_network, _types), query, _selection), Is.Null);

            // 地面に少しだけ埋まった道路は、直せるようにする。
            query.Ground = new Vec3(20, 0.1, 0);
            Assert.That(RoadGripFinder.Find(new RoadIndex(_network, _types), query, _selection), Is.Not.Null);
        }

        [Test]
        public void FreeCorner_ShowsHandlesOnlyWhenSelectedAlone()
        {
            _editor.SetCorner(_road, 0, new RoadCorner
            {
                Position = new Vec3(50, 0, 0), Mode = CornerMode.Free,
                StartLength = 30, StartHandle = 10, EndHandle = 5, EndLength = 20,
            });
            Assert.That(Find(20, 0).Kind, Is.EqualTo(GripKind.Line));
            Assert.That(Grips(), Is.EqualTo(new[] { GripKind.End, GripKind.Corner, GripKind.End }));

            _selection.Select(_network, RoadPointId.Corner(_road, 0));
            AssertHandle(20, 0, GripKind.FreeStart);
            AssertHandle(40, 0, GripKind.FreeStartHandle);
            AssertHandle(50, 5, GripKind.FreeEndHandle);
            AssertHandle(50, 20, GripKind.FreeEnd);
            Assert.That(Grips(), Has.Length.EqualTo(7));

            _selection.Toggle(_network, RoadPointId.Node(_network.FindRoad(_road).StartNodeId));
            Assert.That(Grips(), Has.Length.EqualTo(3));
        }

        [Test]
        public void CurveOfAFreeCorner_IsTheCornerItself()
        {
            var corner = new RoadCorner { Position = new Vec3(50, 0, 0) };
            FreeCorner.Begin(corner, new RoadIndex(_network, _types).Shape(_road).Plan.Corners[0]);
            _editor.SetCorner(_road, 0, corner);
            double middle = 20 * (1 - Math.Sqrt(0.5));

            RoadGrip grip = Find(50 - middle, middle);

            Assert.That(grip.Kind, Is.EqualTo(GripKind.Corner));
            Assert.That(grip.Position, Is.EqualTo(new Vec3(50, 0, 0)));
        }

        [Test]
        public void Selection_ContainsTheGrips()
        {
            int other = _editor.AddRoad("rural-two-lane", new[] { new Vec3(50, 0, 50), new Vec3(100, 0, 50) }).RoadId;
            _selection.SelectRoad(_network, other);

            Assert.That(_selection.Contains(_network, Find(80, 50)));
            Assert.That(_selection.Contains(_network, Find(50, 49.3)), "共有する端");
            Assert.That(_selection.Contains(_network, Find(20, 0)), Is.False);
        }

        private void AssertHandle(double x, double z, GripKind kind)
        {
            RoadGrip grip = Find(x, z);
            Assert.That(grip.Kind, Is.EqualTo(kind));
            Assert.That(grip.Point, Is.EqualTo(RoadPointId.Corner(_road, 0)));
            Assert.That((grip.Position - new Vec3(x, 0, z)).Length, Is.LessThan(1e-6));
        }

        private GripKind[] Grips() =>
            RoadGripFinder.GripsOf(new RoadIndex(_network, _types), _road, _selection).Select(grip => grip.Kind).ToArray();

        private int Add(params Vec3[] points) => _editor.AddRoad(City, points).RoadId;

        private RoadGrip Find(double x, double z) =>
            RoadGripFinder.Find(new RoadIndex(_network, _types), Query(x, z), _selection);

        private static SnapQuery Query(double x, double z) => new SnapQuery
        {
            Ray = new Ray3(new Vec3(x, 50, z), new Vec3(0, -1, 0)),
            Ground = new Vec3(x, 0, z),
            Reach = 1,
        };
    }
}
