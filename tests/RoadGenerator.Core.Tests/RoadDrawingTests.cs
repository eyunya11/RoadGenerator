using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using NUnit.Framework;

namespace RoadGenerator.Core.Tests
{
    public class RoadDrawingTests
    {
        private const string City = "city-two-lane";

        private readonly RoadTypeLibrary _types = new RoadTypeLibrary(StandardRoadTypes.All);
        private RoadNetwork _network;

        [SetUp]
        public void SetUp() => _network = new RoadNetwork();

        [Test]
        public void Preview_LeavesTheNetworkAlone()
        {
            string before = ToJson(_network);
            DrawingPreview preview = Preview(Draft((0, 0, 0)), new Vec3(50, 0, 0));

            Assert.That(preview.Error, Is.EqualTo(EditError.None));
            Assert.That(preview.Length, Is.EqualTo(50));
            Assert.That(preview.Angle, Is.Zero);
            Assert.That(preview.Radius, Is.EqualTo(double.PositiveInfinity));
            Assert.That(preview.Network.Roads.Single().Id, Is.EqualTo(preview.ChangedRoadIds.Single()));
            Assert.That(ToJson(_network), Is.EqualTo(before));
        }

        [TestCase(50, 90)]
        [TestCase(-50, -90)]
        public void Corner_GivesTheAngleAndRadius(double z, double degrees)
        {
            DrawingPreview preview = Preview(Draft((0, 0, 0), (50, 0, 0)), new Vec3(50, 0, z));
            RoadShape shape = Shape(preview.Network, preview.Network.Roads.Single());

            Assert.That(preview.Angle * 180 / Math.PI, Is.EqualTo(degrees).Within(1e-9));
            Assert.That(preview.Radius, Is.EqualTo(shape.Plan.Corners.Single().Radius));
            Assert.That(preview.Radius, Is.EqualTo(50).Within(1e-6));
        }

        [Test]
        public void FirstSegment_IsMeasuredFromTheStartDirection()
        {
            RoadDraft draft = Draft((0, 0, 0));
            draft.SetStartDirection(new Vec2(1, 0));

            Assert.That(Preview(draft, new Vec3(0, 0, 30)).Angle, Is.EqualTo(Math.PI / 2).Within(1e-9));
        }

        [Test]
        public void SteepRoad_IsWarnedAbout()
        {
            DrawingPreview preview = Preview(Draft((0, 0, 0)), new Vec3(50, 5, 0));

            Assert.That(preview.Grade, Is.EqualTo(0.1).Within(1e-9));
            PlacedWarning warning = preview.Warnings.Single();
            Assert.That(warning.Warning.Kind, Is.EqualTo(RoadWarningKind.SteepGrade));
            Assert.That(warning.Position.X, Is.EqualTo(25).Within(1e-6));
            Assert.That(warning.Position.Y, Is.EqualTo(2.5).Within(1e-6));
            Assert.That(Preview(Draft((0, 5, 0)), new Vec3(50, 0, 0)).Grade, Is.EqualTo(-0.1).Within(1e-9));
        }

        [Test]
        public void ContinuingARoad_BecomesOneRoad()
        {
            int road = Add(new Vec3(0, 0, 0), new Vec3(50, 0, 0));
            DrawingPreview preview = Preview(Draft((50, 0, 0)), new Vec3(50, 0, 40));

            Assert.That(preview.Network.Roads.Single().Id, Is.EqualTo(road));
            Assert.That(preview.ChangedRoadIds, Does.Contain(road));
            Assert.That(preview.Radius, Is.EqualTo(40).Within(1e-6));
        }

        [Test]
        public void StartingInTheMiddle_BecomesABranch()
        {
            int road = Add(new Vec3(0, 0, 0), new Vec3(100, 0, 0));
            DrawingPreview preview = Preview(Draft((40, 0, 0)), new Vec3(40, 0, 40));

            Road branch = preview.Network.Roads.Single(r => r.Id != road);
            Assert.That(preview.Network.FindNode(branch.StartNodeId).OnRoadId, Is.EqualTo(road));
        }

        [Test]
        public void NoLength_MakesNothing()
        {
            Add(new Vec3(0, 0, 100), new Vec3(50, 0, 100));
            DrawingPreview preview = Preview(Draft((0, 0, 0)), new Vec3(0, 0, 0));

            Assert.That(preview.Error, Is.EqualTo(EditError.TooShort));
            Assert.That(preview.ChangedRoadIds, Is.Empty);
            Assert.That(preview.Warnings, Is.Empty);
            Assert.That(ToJson(preview.Network), Is.EqualTo(ToJson(_network)));
            Assert.That(preview.Length, Is.Zero);
            Assert.That(preview.Grade, Is.Zero);
        }

        [Test]
        public void OnePoint_IsNotARoad()
        {
            string before = ToJson(_network);

            Assert.That(Commit(Draft((0, 0, 0))).Error, Is.EqualTo(EditError.TooShort));
            Assert.That(Commit(Draft()).Error, Is.EqualTo(EditError.TooShort));
            Assert.That(ToJson(_network), Is.EqualTo(before));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void Commit_MakesWhatThePreviewShowed(bool isParallel)
        {
            Add(new Vec3(0, 0, 0), new Vec3(50, 0, 0));
            RoadDraft draft = Draft((50, 0, 0), (100, 2, 30));
            draft.IsParallel = isParallel;
            draft.ParallelGap = 20;
            var aim = new Vec3(90, 0, 120);
            string shown = ToJson(Preview(draft, aim).Network);
            draft.Points.Add(aim);
            Commit(draft);

            Assert.That(ToJson(_network), Is.EqualTo(shown));
        }

        [TestCase(20)]
        [TestCase(-20)]
        public void Parallel_KeepsTheGapInCurves(double gap)
        {
            // 左、右、右と曲がる。
            RoadDraft draft = Draft((0, 0, 0), (120, 3, 0), (160, 0, 100), (300, 6, 110), (330, 6, -20));
            draft.IsParallel = true;
            draft.ParallelGap = gap;
            var editor = new RoadNetworkEditor(_network, _types);
            EditResult result = RoadDrawing.Commit(editor, draft);

            Assert.That(result.Success);
            Assert.That(editor.ChangedRoadIds, Is.EqualTo(_network.Roads.Select(road => road.Id)));
            Assert.That(_network.Roads, Has.Count.EqualTo(2));
            RoadShape main = Shape(_network, _network.FindRoad(result.RoadId));
            RoadShape second = Shape(_network, _network.Roads.Single(road => road.Id != result.RoadId));
            for (double distance = 0; distance <= main.Length; distance += 1)
            {
                PlanPoint point = main.Plan.PointAt(distance);
                PlanNearest nearest = second.Plan.Nearest(point.Position);
                Assert.That(nearest.Gap, Is.EqualTo(20).Within(0.01), $"{distance}");
                Assert.That(Vec2.Cross(point.Direction, nearest.Position - point.Position) < 0, Is.EqualTo(gap > 0));
            }

            Assert.That(second.Plan.Corners.Select(corner => corner.Issue), Is.All.EqualTo(CornerIssue.None));
            Assert.That(second.PointAt(second.Length).Position.Y, Is.EqualTo(6).Within(1e-9));
        }

        [Test]
        public void ParallelInsideASharpCorner_IsStillMade()
        {
            RoadDraft draft = Draft((0, 0, 0), (60, 0, 0), (60, 0, 15), (120, 0, 15));
            draft.IsParallel = true;
            draft.ParallelGap = -20;
            Assert.That(Commit(draft).Success);

            Road second = _network.Roads[1];
            Assert.That(second.Corners[0].Mode, Is.EqualTo(CornerMode.Largest));
            Assert.That(second.Corners[1].Mode, Is.EqualTo(CornerMode.Fixed));
            Assert.That(Shape(_network, second).PointAt(5).Position.IsFinite);
        }

        [Test]
        public void ParallelOfAFoldedRoad_IsLeftOut()
        {
            RoadDraft draft = Draft((0, 0, 0), (100, 0, 0), (0, 0, 0.5));
            draft.IsParallel = true;
            draft.ParallelGap = 20;

            Assert.That(Commit(draft).Success);
            Assert.That(_network.Roads, Has.Count.EqualTo(1));
        }

        [TestCase(double.NaN)]
        [TestCase(0)]
        public void UselessGap_MakesOnlyOneRoad(double gap)
        {
            RoadDraft draft = Draft((0, 0, 0), (100, 0, 0));
            draft.IsParallel = true;
            draft.ParallelGap = gap;

            Assert.That(Commit(draft).Success);
            Assert.That(_network.Roads, Has.Count.EqualTo(1));
        }

        [Test]
        public void StartDirection_CanBeCleared()
        {
            RoadDraft draft = Draft();
            Assert.That(draft.StartDirection, Is.Null);
            draft.SetStartDirection(new Vec2(0, 1));
            Assert.That(draft.StartDirection.Value.Z, Is.EqualTo(1));
            draft.SetStartDirection(null);
            Assert.That(draft.StartDirection, Is.Null);
        }

        [Test]
        public void WideRoadOverANarrowOne_ShowsWhatHappensToBoth()
        {
            int narrow = Add(new Vec3(-100, 0, 0), new Vec3(100, 0, 0));
            string before = ToJson(_network);
            RoadDraft draft = Draft((-50, 0.5, -80));
            draft.TypeId = "city-avenue";

            DrawingPreview preview = Preview(draft, new Vec3(50, 0.5, 80));

            Assert.That(preview.ChangedRoadIds, Does.Contain(narrow));
            RoadShape shape = Shape(preview.Network, preview.Network.FindRoad(narrow));
            Assert.That(shape.Heights.HeightAt(100), Is.EqualTo(0.5).Within(1e-3));
            Assert.That(preview.Warnings.Select(warning => warning.Warning.Kind),
                Is.EqualTo(new[] { RoadWarningKind.SharpCrossing }));
            Assert.That(ToJson(_network), Is.EqualTo(before));
        }

        [Test]
        public void GroundLift_PutsTheLowestSurfaceJustAboveTheGround()
        {
            foreach (RoadType type in StandardRoadTypes.All)
            {
                double lowest = SectionLayout.Build(type.Ground, true).Strips
                    .Min(strip => Math.Min(strip.LeftHeight, strip.RightHeight));
                Assert.That(RoadDrawing.GroundLift(type) + lowest, Is.EqualTo(0.05).Within(1e-9), type.Id);
            }

            Assert.That(RoadDrawing.GroundLift(null), Is.EqualTo(0.05));
        }

        private static string ToJson(RoadNetwork network) =>
            JsonSerializer.Serialize(network, new JsonSerializerOptions { IncludeFields = true });

        private static RoadDraft Draft(params (double X, double Y, double Z)[] points) => new RoadDraft
        {
            TypeId = City,
            Points = points.Select(point => new Vec3(point.X, point.Y, point.Z)).ToList(),
        };

        private DrawingPreview Preview(RoadDraft draft, Vec3 aim) => RoadDrawing.Preview(_network, _types, draft, aim);

        private EditResult Commit(RoadDraft draft) =>
            RoadDrawing.Commit(new RoadNetworkEditor(_network, _types), draft);

        private int Add(params Vec3[] points) => new RoadNetworkEditor(_network, _types).AddRoad(City, points).RoadId;

        private RoadShape Shape(RoadNetwork network, Road road) => RoadShapeBuilder.Build(network, road, _types);
    }
}
