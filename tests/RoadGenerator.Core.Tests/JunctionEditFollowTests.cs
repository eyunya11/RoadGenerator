using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace RoadGenerator.Core.Tests
{
    /// <summary>道路を編集したあとも、手で変えた設備が同じ口に付いているか。</summary>
    public class JunctionEditFollowTests : JunctionFixture
    {
        private int _road;
        private int _other;

        /// <summary>西から東への道路と、南から北への道路。東の口の横断歩道だけを変える。</summary>
        [SetUp]
        public void AddCross()
        {
            _road = AddThrough(City, 90);
            _other = AddThrough(Rural, 0);
            Turn(_road, true, EquipmentChoice.Off);
        }

        [Test]
        public void MovedRoad_KeepsItsEdit()
        {
            int place = Network.Crossings.Single().Id;
            Editor.MovePoints(new[] { RoadPointId.Node(Start(_road).Id), RoadPointId.Node(End(_road).Id) }, new Vec3(0, 0, 20));

            Assert.That(Network.JunctionEdits.Single().PlaceIds, Is.EqualTo(new[] { place }));
            AssertMouth(_road, true);
        }

        [Test]
        public void ReversedRoad_TurnsItsMouth()
        {
            Editor.Reverse(_other);
            AssertMouth(_road, true);
            Editor.Reverse(_road);
            AssertMouth(_road, false);
        }

        [Test]
        public void SplitBeforeTheCrossing_MovesTheMouthToTheSecondRoad()
        {
            int second = Editor.Split(_road, 90).RoadId;
            AssertMouth(second, true);
        }

        [Test]
        public void SplitAfterTheCrossing_KeepsTheMouth()
        {
            Editor.Split(_road, 110);
            AssertMouth(_road, true);
        }

        [Test]
        public void SplitOnTheCrossing_AndJoined_KeepsEveryMouth()
        {
            Turn(_road, false, EquipmentChoice.On);
            Turn(_other, true, EquipmentChoice.On);
            Turn(_other, false, EquipmentChoice.Off);
            Editor.SetJunctionControl(Network.Crossings.Single().Id, JunctionControl.Stop);
            int second = Editor.Split(_road, 100).RoadId;
            JunctionEdit split = Network.JunctionEdits.Single();

            Assert.That(Network.Crossings, Is.Empty);
            Assert.That(split.PlaceIds, Is.EqualTo(new[] { End(_road).Id }));
            Assert.That(split.Control, Is.EqualTo(JunctionControl.Stop));
            Assert.That(Choices(split), Is.EquivalentTo(new[]
            {
                (second, true, EquipmentChoice.Off), (_road, false, EquipmentChoice.On),
                (_other, true, EquipmentChoice.On), (_other, false, EquipmentChoice.Off),
            }));

            Assert.That(Editor.Join(End(_road).Id).Success);
            JunctionEdit joined = Network.JunctionEdits.Single();
            Assert.That(joined.PlaceIds, Is.EqualTo(new[] { Network.Crossings.Single().Id }));
            Assert.That(joined.Control, Is.EqualTo(JunctionControl.Stop));
            Assert.That(Choices(joined), Is.EquivalentTo(new[]
            {
                (_road, true, EquipmentChoice.Off), (_road, false, EquipmentChoice.On),
                (_other, true, EquipmentChoice.On), (_other, false, EquipmentChoice.Off),
            }));
        }

        [Test]
        public void JoinedWithAReversedRoad_TurnsTheMouth()
        {
            // 東の端から引き足す道路に、別の交差点を作る。引き足す道路は、東から西へ引く。
            int added = Add(Rural, At(90, 300), At(90, 100));
            Add(City, (200, 0, -50), (200, 0, 50));
            int place = Network.Crossings.Single(crossing =>
                crossing.FirstRoadId == added || crossing.SecondRoadId == added).Id;
            Editor.SetMouths(new[] { (place, new MouthEdit { RoadId = added, StopLine = EquipmentChoice.Off }) });
            Editor.SetType(added, City);
            Assert.That(Editor.Join(End(_road).Id).Success);

            MouthEdit mouth = Network.JunctionEdits.Single(edit => edit.PlaceIds[0] == place).Mouths.Single();
            Assert.That((mouth.RoadId, mouth.LeavesForward), Is.EqualTo((_road, true)));
        }

        [Test]
        public void RemovedRoad_RemovesTheEdit()
        {
            Editor.RemoveRoad(_other);
            Assert.That(Network.JunctionEdits, Is.Empty);
        }

        [Test]
        public void RemovedBranch_RemovesOnlyItsMouth()
        {
            Use(new RoadNetwork());
            int[] ids = AddEnds((City, 0), (Rural, 90), (City, 180), (Rural, 270));
            int place = Start(ids[0]).Id;
            Editor.SetMouths(new[]
            {
                (place, new MouthEdit { RoadId = ids[0], LeavesForward = true, StopLine = EquipmentChoice.Off }),
                (place, new MouthEdit { RoadId = ids[1], LeavesForward = true, StopLine = EquipmentChoice.Off }),
            });
            Editor.RemoveRoad(ids[1]);
            AssertMouth(ids[0], true);
        }

        [Test]
        public void SplitHostOfABranch_MovesTheMouths()
        {
            Use(new RoadNetwork());
            int host = AddThrough(City, 90);
            int branch = AddFrom(Rural, 0);
            int place = Start(branch).Id;
            Assert.That(Start(branch).OnRoadId, Is.EqualTo(host));
            Editor.SetMouths(new[]
            {
                (place, new MouthEdit { RoadId = host, LeavesForward = true, StopLine = EquipmentChoice.Off }),
                (place, new MouthEdit { RoadId = host, StopLine = EquipmentChoice.On }),
            });
            int second = Editor.Split(host, 100).RoadId;
            JunctionEdit edit = Network.JunctionEdits.Single();

            Assert.That(edit.PlaceIds, Is.EqualTo(new[] { Start(branch).Id }));
            Assert.That(edit.Mouths.Select(mouth => (mouth.RoadId, mouth.LeavesForward)),
                Is.EquivalentTo(new[] { (second, true), (host, false) }));
        }

        [Test]
        public void SelfCrossingRoad_SplitBetween_KeepsBothMouths()
        {
            Use(new RoadNetwork());
            int road = Add(City, (-100, 0, 0), (100, 0, 0), (100, 0, 100), (0, 0, 100), (0, 0, -100));
            RoadCrossing crossing = Network.Crossings.Single();
            Assert.That(crossing.FirstRoadId, Is.EqualTo(crossing.SecondRoadId));
            Editor.SetMouths(new[]
            {
                (crossing.Id, new MouthEdit { RoadId = road, LeavesForward = true, Crosswalk = EquipmentChoice.Off }),
            });
            int second = Editor.Split(road, 180).RoadId;

            Assert.That(Network.JunctionEdits.Single().Mouths.Select(mouth => (mouth.RoadId, mouth.LeavesForward)),
                Is.EquivalentTo(new[] { (road, true), (second, true) }));
        }

        [Test]
        public void EditOfAMissingPlace_IsKept()
        {
            Network.JunctionEdits.Add(new JunctionEdit { PlaceIds = { 999 }, Control = JunctionControl.Stop });
            Editor.Reverse(_road);
            Assert.That(Network.JunctionEdits, Has.Count.EqualTo(2));
        }

        [Test]
        public void CopiedRoad_HasNoEdits()
        {
            var selection = new RoadSelection();
            selection.ToggleRoad(Network, _road);
            RoadPath.TryFind(new RoadIndex(Network, Types), selection, out RoadPath path);
            Assert.That(RoadTidying.CopyParallel(Editor, path, new CopyPlan { Gap = 20 }).Success);
            Assert.That(Network.JunctionEdits.Single().Mouths, Has.Count.EqualTo(1));
        }

        private void Turn(int road, bool leavesForward, EquipmentChoice crosswalk) => Editor.SetMouths(new[]
        {
            (Network.Crossings.Single().Id,
                new MouthEdit { RoadId = road, LeavesForward = leavesForward, Crosswalk = crosswalk }),
        });

        private void AssertMouth(int road, bool leavesForward)
        {
            MouthEdit mouth = Network.JunctionEdits.Single().Mouths.Single();
            Assert.That((mouth.RoadId, mouth.LeavesForward), Is.EqualTo((road, leavesForward)));
        }

        private static IEnumerable<(int, bool, EquipmentChoice)> Choices(JunctionEdit edit) =>
            edit.Mouths.Select(mouth => (mouth.RoadId, mouth.LeavesForward, mouth.Crosswalk));
    }
}
