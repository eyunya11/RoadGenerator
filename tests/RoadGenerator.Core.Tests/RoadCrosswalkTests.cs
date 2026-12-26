using System;
using System.Linq;
using NUnit.Framework;

namespace RoadGenerator.Core.Tests
{
    public class RoadCrosswalkTests : JunctionFixture
    {
        private int _road;

        [SetUp]
        public void AddBentRoad()
        {
            _road = Add(City, (0, 0, 0), (200, 0, 0), (200, 0, 200));
            Editor.SetCorner(_road, 0, new RoadCorner { Position = new Vec3(200, 0, 0), Mode = CornerMode.Fixed, Radius = 30 });
        }

        [Test]
        public void Added_Moved_Removed()
        {
            EditResult added = Editor.AddCrosswalk(_road, 50);
            Assert.That(added.Success);
            Assert.That(added.ChangedRoadIds, Is.EqualTo(new[] { _road }));
            RoadCrosswalk crosswalk = Network.Crosswalks.Single();
            Assert.That(crosswalk.Distance, Is.EqualTo(50));
            Assert.That(Network.Version, Is.EqualTo(5));
            Assert.That(crosswalk.Id, Is.LessThan(Network.NextId));

            Assert.That(Editor.MoveCrosswalk(crosswalk.Id, 52).Success);
            Assert.That(crosswalk.Distance, Is.EqualTo(52));
            Assert.That(Editor.RemoveCrosswalk(crosswalk.Id).Success);
            Assert.That(Network.Crosswalks, Is.Empty);
        }

        [Test]
        public void TooNear_IsRefused()
        {
            Add(Rural, (100, 0, -50), (100, 0, 50));
            Assert.That(Editor.AddCrosswalk(_road, 50).Success);
            int id = Network.Crosswalks[0].Id;
            FindAll();
            double mouth = Index.GapsOf(_road).Single().Start;

            AssertRefused(EditError.NoRoom, () => Editor.AddCrosswalk(_road, 3));
            AssertRefused(EditError.NoRoom, () => Editor.AddCrosswalk(_road, Shape(_road).Length - 3));
            AssertRefused(EditError.NoRoom, () => Editor.AddCrosswalk(_road, mouth - 3));
            AssertRefused(EditError.NoRoom, () => Editor.AddCrosswalk(_road, 100));
            AssertRefused(EditError.NoRoom, () => Editor.AddCrosswalk(_road, 55));
            AssertRefused(EditError.NoRoom, () => Editor.MoveCrosswalk(id, 3));
            AssertRefused(EditError.NotFinite, () => Editor.AddCrosswalk(_road, double.NaN));
            AssertRefused(EditError.NotFound, () => Editor.AddCrosswalk(999, 50));
            AssertRefused(EditError.NotFound, () => Editor.MoveCrosswalk(999, 50));
            AssertRefused(EditError.NotFound, () => Editor.RemoveCrosswalk(999));
        }

        [Test]
        public void EditedRoad_KeepsThePlace()
        {
            Editor.AddCrosswalk(_road, 50);
            Vec3 place = Place();
            Check(() => Editor.MoveCorner(_road, 0, new Vec3(230, 0, 0)));
            Check(() => Editor.MoveNode(Road(_road).EndNodeId, new Vec3(230, 0, 250)));
            Check(() => Editor.Reverse(_road));
            Check(() => Editor.Split(_road, 100));
            Check(() => Editor.Join(Road(_road).EndNodeId));
            Check(() => Editor.Reverse(_road));
            Check(() => Editor.Split(_road, 20));
            Assert.That(Network.Crosswalks.Single().RoadId, Is.Not.EqualTo(_road));
            Check(() => Editor.Join(Road(_road).EndNodeId));
            Assert.That(Network.Crosswalks.Single().RoadId, Is.EqualTo(_road));

            void Check(Func<EditResult> edit)
            {
                Assert.That(edit().Success);
                AssertNear(Place(), place, 0.01);
            }
        }

        [Test]
        public void RemovedRoad_RemovesIt_AndCopyDoesNotTakeIt()
        {
            Editor.AddCrosswalk(_road, 50);
            var selection = new RoadSelection();
            selection.ToggleRoad(Network, _road);
            RoadPath.TryFind(new RoadIndex(Network, Types), selection, out RoadPath path);
            Assert.That(RoadTidying.CopyParallel(Editor, path, new CopyPlan { Gap = 20 }).Success);
            Assert.That(Network.Crosswalks, Has.Count.EqualTo(1));
            Editor.RemoveRoad(_road);
            Assert.That(Network.Crosswalks, Is.Empty);
        }

        private Vec3 Place()
        {
            RoadCrosswalk crosswalk = Network.Crosswalks.Single();
            return Shape(crosswalk.RoadId).PointAt(crosswalk.Distance).Position;
        }
    }
}
