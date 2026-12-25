using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using NUnit.Framework;

namespace RoadGenerator.Core.Tests
{
    public class RoadEditingTests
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
            _road = Add((0, 0), (50, 0), (50, 50));
        }

        [Test]
        public void PullingALine_AddsACorner()
        {
            _editor.SetCorner(_road, 0, Fixed(20));

            EditResult result = Drag(Find(20, 0), new Vec3(20, 0, 10));

            Assert.That(result.RoadId, Is.EqualTo(_road));
            Assert.That(Corners(), Has.Length.EqualTo(2));
            Assert.That(Corners()[0].Position, Is.EqualTo(new Vec3(20, 0, 10)));
            Assert.That(Corners()[0].Mode, Is.EqualTo(CornerMode.Largest));
        }

        [Test]
        public void LoweringABridge_WarnsAboutTheRoom()
        {
            int bridge = _editor.AddRoad(City, new[] { new Vec3(20, 5.5, -40), new Vec3(20, 5.5, 40) }).RoadId;
            Assert.That(Warnings(5.5), Is.Empty);
            Assert.That(Warnings(4.7), Is.EqualTo(new[] { RoadWarningKind.LowClearance }));

            RoadWarningKind[] Warnings(double height) => RoadEditing.Preview(_network, _types, editor =>
            {
                Road road = _network.FindRoad(bridge);
                return editor.Reshape(
                    new[] { road.StartNodeId, road.EndNodeId }.ToDictionary(
                        id => id, id => new Vec3(_network.FindNode(id).Position.Plan, height)),
                    new Dictionary<int, RoadLine>());
            }).Warnings.Select(warning => warning.Warning.Kind).ToArray();
        }

        [Test]
        public void PullingALineAlongItself_ChangesNothing()
        {
            _editor.SetCorner(_road, 0, Fixed(20));
            string before = ToJson(_network);

            Assert.That(Drag(Find(20, 0), new Vec3(22, 0, 0.05)).Success);
            Assert.That(ToJson(_network), Is.EqualTo(before));
        }

        [TestCase(0, 0)]
        [TestCase(2, 1)]
        public void CornerOnTheLine_IsRemovedUnlessItHasItsOwnHeight(double height, int corners)
        {
            Drag(Find(50, 0), new Vec3(25, height, 25));

            Assert.That(Corners(), Has.Length.EqualTo(corners));
        }

        [Test]
        public void CornerOnTheEnd_IsRemoved()
        {
            Assert.That(Drag(Find(50, 0), new Vec3(0, 0, 0)).Success);
            Assert.That(Corners(), Is.Empty);
        }

        [Test]
        public void End_JoinsTheOtherRoad()
        {
            Add((50, 80), (90, 80));

            EditResult result = Drag(Find(50, 50), new Vec3(50, 0, 80));

            Assert.That(result.RoadId, Is.EqualTo(_road));
            Assert.That(_network.Roads, Has.Count.EqualTo(1));
            Assert.That(Corners(), Has.Length.EqualTo(2));
        }

        [TestCase(20.4, false, CornerMode.Fixed, 20)]
        [TestCase(20.4, true, CornerMode.Fixed, 20.4)]
        [TestCase(1, false, CornerMode.Fixed, 0)]
        [TestCase(49, false, CornerMode.Largest, 0)]
        [TestCase(80, false, CornerMode.Largest, 0)]
        public void Curve_ChangesTheRadius(double wanted, bool isFine, CornerMode mode, double radius)
        {
            _editor.SetCorner(_road, 0, Fixed(30));
            double share = Math.Sqrt(0.5);
            double middle = 30 * (1 - share);
            RoadGrip grip = Find(50 - middle, middle);
            Assert.That(grip.Kind, Is.EqualTo(GripKind.Curve));

            // 角から見て、カーブの真ん中は半径に比例して離れる。
            double move = (wanted - 30) * (1 - share);
            Drag(grip, grip.Position + new Vec3(-move, 0, move), isFine);

            Assert.That(Corners()[0].Mode, Is.EqualTo(mode));
            if (mode == CornerMode.Fixed)
            {
                double smallest = Shape().Plan.Corners[0].SmallestRadius;
                Assert.That(Corners()[0].Radius, Is.EqualTo(radius == 0 ? smallest : radius).Within(1e-6));
            }
        }

        [Test]
        public void LargeRadius_IsRoundedToFive()
        {
            int road = Add((0, 200), (400, 200), (400, 600));
            _editor.SetCorner(road, 0, new RoadCorner
            {
                Position = new Vec3(400, 0, 200), Mode = CornerMode.Fixed, Radius = 150,
            });
            double share = Math.Sqrt(0.5);
            double middle = 150 * (1 - share);

            RoadGrip grip = Find(400 - middle, 200 + middle);
            Drag(grip, grip.Position + new Vec3(-7.4 * (1 - share), 0, 7.4 * (1 - share)));

            Assert.That(_network.FindRoad(road).Corners[0].Radius, Is.EqualTo(155));
        }

        [Test]
        public void ManySelected_MoveTogether()
        {
            int other = Add((0, 200), (50, 200), (50, 250));
            _selection.ToggleRoad(_network, _road);
            _selection.Toggle(_network, RoadPointId.Corner(other, 0));

            Drag(Find(0, 0), new Vec3(10, 0, 0));

            Assert.That(Points(_road), Is.EqualTo(new[] { new Vec3(10, 0, 0), new Vec3(60, 0, 0), new Vec3(60, 0, 50) }));
            Assert.That(Points(other), Is.EqualTo(new[] { new Vec3(0, 0, 200), new Vec3(60, 0, 200), new Vec3(50, 0, 250) }));
        }

        [Test]
        public void GrabbingSomethingElse_LeavesTheSelectionAlone()
        {
            int other = Add((0, 200), (50, 200), (50, 250));
            _selection.ToggleRoad(_network, other);
            _selection.Toggle(_network, RoadPointId.Corner(other, 0));

            Drag(Find(0, 0), new Vec3(-10, 0, 0));

            Assert.That(Points(other)[0], Is.EqualTo(new Vec3(0, 0, 200)));
            Assert.That(Points(_road)[0], Is.EqualTo(new Vec3(-10, 0, 0)));
        }

        [Test]
        public void FreeHandles_MoveAlongTheLines()
        {
            BeginFree(30);
            RoadCorner before = Corners()[0];

            Drag(Find(20, 0), new Vec3(10, 0, 3));
            RoadCorner longer = Corners()[0];
            Assert.That(longer.StartLength, Is.EqualTo(40).Within(1e-6));
            Assert.That(longer.StartHandle / 40, Is.EqualTo(before.StartHandle / 30).Within(1e-6));
            Assert.That(longer.EndLength, Is.EqualTo(before.EndLength));

            Drag(Find(50, 30), new Vec3(50, 0, 99));
            Assert.That(Corners()[0].EndLength, Is.EqualTo(50).Within(1e-6));
            Drag(Find(50, 50, GripKind.FreeEnd), new Vec3(50, 0, -5));
            Assert.That(Corners()[0].EndLength, Is.EqualTo(0.5).Within(1e-6));
        }

        [Test]
        public void FreeHandle_StopsBeforeTheEndOfTheCurve()
        {
            _editor.MoveNode(_network.FindRoad(_road).EndNodeId, new Vec3(50 + 50 * Math.Cos(Math.PI / 6), 0, 25));
            BeginFree(30);
            double length = Corners()[0].StartLength;
            double handle = Corners()[0].StartHandle;
            double endHandle = Corners()[0].EndHandle;

            Drag(Find(50 - handle, 0), new Vec3(-20, 0, 0));
            Assert.That(Corners()[0].StartHandle, Is.EqualTo(length * 0.9).Within(1e-6));
            Assert.That(Corners()[0].EndHandle, Is.EqualTo(endHandle));

            Drag(Find(50 - length * 0.9, 0), new Vec3(60, 0, 0));
            Assert.That(Corners()[0].StartHandle, Is.EqualTo(0));
        }

        [Test]
        public void Lift_RaisesOnlyFreePoints()
        {
            _editor.SetCorner(_road, 0, Fixed(20));
            int branch = Add((10, 0), (10, -40));
            RoadPointId attached = RoadPointId.Node(_network.FindRoad(branch).StartNodeId);
            _selection.Select(_network, attached);
            Assert.That(RoadEditing.Lift(_editor, _selection, 1).Error, Is.EqualTo(EditError.NotFound));

            _selection.ToggleRoad(_network, branch);
            Assert.That(RoadEditing.Lift(_editor, _selection, 0.1).Success);
            Assert.That(Points(branch).Select(point => point.Y), Is.EqualTo(new[] { 0, 0.1 }).Within(1e-9));
        }

        [TestCase(true)]
        [TestCase(false)]
        public void Delete_RemovesCornersAndRoads(bool isAscending)
        {
            int corners = Add((0, 200), (50, 200), (50, 250), (90, 250), (90, 300));
            foreach (int index in isAscending ? new[] { 0, 2 } : new[] { 2, 0 })
            {
                _selection.Toggle(_network, RoadPointId.Corner(corners, index));
            }

            _selection.ToggleRoad(_network, _road);
            _selection.Toggle(_network, RoadPointId.Corner(_road, 0));

            Assert.That(RoadEditing.Delete(_editor, _selection).Success);
            Assert.That(_network.FindRoad(_road), Is.Null);
            Assert.That(Points(corners), Is.EqualTo(new[] { new Vec3(0, 0, 200), new Vec3(50, 0, 250), new Vec3(90, 0, 300) }));
        }

        [Test]
        public void DeletingOnlyAnEnd_IsRefused()
        {
            _selection.Select(_network, RoadPointId.Node(_network.FindRoad(_road).StartNodeId));

            Assert.That(RoadEditing.Delete(_editor, _selection).Error, Is.EqualTo(EditError.NotFound));
        }

        [Test]
        public void Preview_IsTheSameAsTheRealEdit()
        {
            Add((50, 80), (90, 80));
            RoadGrip grip = Find(50, 50);
            string before = ToJson(_network);
            Func<RoadNetworkEditor, EditResult> edit =
                editor => RoadEditing.Drag(editor, grip, _selection, new Vec3(50, 0, 80), false);

            EditPreview preview = RoadEditing.Preview(_network, _types, edit);
            Assert.That(ToJson(_network), Is.EqualTo(before));
            Assert.That(preview.RoadId, Is.EqualTo(_road));
            Assert.That(preview.ChangedRoadIds, Has.Count.EqualTo(2));

            edit(_editor);
            Assert.That(ToJson(preview.Network), Is.EqualTo(ToJson(_network)));
        }

        [Test]
        public void RefusedPreview_ShowsTheRoadsAsTheyAre()
        {
            int road = Add((0, 200), (50, 200));
            RoadGrip grip = Find(0, 200);

            EditPreview preview = RoadEditing.Preview(_network, _types, editor =>
            {
                editor.RemoveRoad(_road);
                return RoadEditing.Drag(editor, grip, _selection, new Vec3(49.9, 0, 200), false);
            });

            Assert.That(preview.Error, Is.EqualTo(EditError.TooShort));
            Assert.That(preview.ChangedRoadIds, Is.Empty);
            Assert.That(ToJson(preview.Network), Is.EqualTo(ToJson(_network)));
            Assert.That(_network.FindRoad(road), Is.Not.Null);
        }

        [Test]
        public void Preview_FindsWarnings()
        {
            RoadGrip grip = Find(50, 50);

            EditPreview preview = RoadEditing.Preview(
                _network, _types, editor => RoadEditing.Drag(editor, grip, _selection, new Vec3(50, 20, 50), false));

            Assert.That(preview.Warnings.Select(item => item.Warning.Kind), Does.Contain(RoadWarningKind.SteepGrade));
        }

        [Test]
        public void SetType_ChangesEveryRoad()
        {
            int other = Add((0, 100), (50, 100));

            Assert.That(RoadEditing.SetType(_editor, new[] { _road, other }, "rural-narrow").Success);
            Assert.That(_network.Roads.Select(road => road.TypeId), Is.All.EqualTo("rural-narrow"));
            Assert.That(
                RoadEditing.SetType(_editor, new[] { _road }, "なし").Error, Is.EqualTo(EditError.UnknownType));
            Assert.That(
                RoadEditing.SetType(_editor, Array.Empty<int>(), City).Error, Is.EqualTo(EditError.NotFound));
        }

        [Test]
        public void SetRadius_ChangesTheCorners()
        {
            RoadPointId[] corners = { RoadPointId.Corner(_road, 0) };

            Assert.That(RoadEditing.SetRadius(_editor, corners, 20).Success);
            Assert.That((Corners()[0].Mode, Corners()[0].Radius), Is.EqualTo((CornerMode.Fixed, 20.0)));

            foreach (double wrong in new[] { 0, -5, double.NaN, double.PositiveInfinity })
            {
                Assert.That(RoadEditing.SetRadius(_editor, corners, wrong).Success, Is.False, $"{wrong}");
            }

            Assert.That(Corners()[0].Radius, Is.EqualTo(20));
            Assert.That(RoadEditing.SetRadius(_editor, corners, null).Success);
            Assert.That(Corners()[0].Mode, Is.EqualTo(CornerMode.Largest));
            Assert.That(
                RoadEditing.SetRadius(_editor, new[] { RoadPointId.Node(1) }, 20).Error,
                Is.EqualTo(EditError.NotFound));
        }

        [Test]
        public void BeginAndEndFree_KeepTheShapeAndTheOldSetting()
        {
            _editor.SetCorner(_road, 0, Fixed(20));
            double length = Shape().Length;
            RoadPointId corner = RoadPointId.Corner(_road, 0);

            Assert.That(RoadEditing.BeginFree(_editor, corner).Success);
            Assert.That(Corners()[0].Mode, Is.EqualTo(CornerMode.Free));
            Assert.That(Shape().Length, Is.EqualTo(length).Within(0.01));
            Assert.That(RoadEditing.BeginFree(_editor, corner).Success, Is.False);

            Assert.That(RoadEditing.EndFree(_editor, corner).Success);
            Assert.That((Corners()[0].Mode, Corners()[0].Radius), Is.EqualTo((CornerMode.Fixed, 20.0)));
            Assert.That(RoadEditing.EndFree(_editor, corner).Success, Is.False);
        }

        [Test]
        public void StraightCorner_CannotBeginFree()
        {
            _editor.MoveCorner(_road, 0, new Vec3(25, 0, 25));

            Assert.That(
                RoadEditing.BeginFree(_editor, RoadPointId.Corner(_road, 0)).Error, Is.EqualTo(EditError.NotFound));
        }

        private static readonly JsonSerializerOptions Json = new JsonSerializerOptions { IncludeFields = true };

        private static string ToJson(RoadNetwork network) => JsonSerializer.Serialize(network, Json);

        private static RoadCorner Fixed(double radius) =>
            new RoadCorner { Position = new Vec3(50, 0, 0), Mode = CornerMode.Fixed, Radius = radius };

        private void BeginFree(double radius)
        {
            _editor.SetCorner(_road, 0, Fixed(radius));
            RoadCorner corner = Corners()[0].Clone();
            Assert.That(FreeCorner.Begin(corner, Shape().Plan.Corners[0]));
            _editor.SetCorner(_road, 0, corner);
            _selection.Select(_network, RoadPointId.Corner(_road, 0));
        }

        private int Add(params (double X, double Z)[] points) =>
            _editor.AddRoad(City, points.Select(p => new Vec3(p.X, 0, p.Z)).ToArray()).RoadId;

        private RoadCorner[] Corners() => _network.FindRoad(_road).Corners.ToArray();

        private RoadShape Shape() => RoadShapeBuilder.Build(_network, _network.FindRoad(_road), _types);

        private Vec3[] Points(int id)
        {
            Road road = _network.FindRoad(id);
            return road.Corners.Select(corner => corner.Position)
                .Prepend(_network.FindNode(road.StartNodeId).Position)
                .Append(_network.FindNode(road.EndNodeId).Position).ToArray();
        }

        private RoadGrip Find(double x, double z, GripKind? kind = null)
        {
            var index = new RoadIndex(_network, _types);
            RoadGrip grip = RoadGripFinder.Find(index, new SnapQuery
            {
                Ray = new Ray3(new Vec3(x, 50, z), new Vec3(0, -1, 0)), Ground = new Vec3(x, 0, z), Reach = 1,
            }, _selection);
            Assert.That(kind == null || grip.Kind == kind);
            return grip;
        }

        private EditResult Drag(RoadGrip grip, Vec3 to, bool isFine = false) =>
            RoadEditing.Drag(_editor, grip, _selection, to, isFine);
    }
}
