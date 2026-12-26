using System.Linq;
using NUnit.Framework;

namespace RoadGenerator.Core.Tests
{
    public class EquipmentEditingTests : JunctionFixture
    {
        private int _road;
        private int _place;

        [SetUp]
        public void AddCross()
        {
            _road = AddThrough(City, 90);
            AddThrough(Rural, 0);
            _place = Network.Crossings.Single().Id;
        }

        [Test]
        public void Control_IsSaved_AndClearedByAuto()
        {
            EditResult result = Editor.SetJunctionControl(_place, JunctionControl.Stop);
            Assert.That(result.Success);
            Assert.That(result.ChangedRoadIds, Is.EqualTo(Network.Roads.Select(road => road.Id)));
            Assert.That(Network.JunctionEdits.Single().Control, Is.EqualTo(JunctionControl.Stop));
            Assert.That(Network.Version, Is.EqualTo(5));

            Assert.That(Editor.SetJunctionControl(_place, JunctionControl.Auto).Success);
            Assert.That(Network.JunctionEdits, Is.Empty);
            AssertRefused(EditError.NotFound, () => Editor.SetJunctionControl(999, JunctionControl.Stop));
        }

        [Test]
        public void Mouth_KeepsOnlyTheLastEdit()
        {
            Set(new MouthEdit { RoadId = _road, Crosswalk = EquipmentChoice.Off });
            Set(new MouthEdit { RoadId = _road, LeavesForward = true, StopLine = EquipmentChoice.On });
            Set(new MouthEdit { RoadId = _road, StopSign = EquipmentChoice.Off });
            MouthEdit[] mouths = Network.JunctionEdits.Single().Mouths.ToArray();

            Assert.That(mouths, Has.Length.EqualTo(2));
            MouthEdit changed = mouths.Single(mouth => !mouth.LeavesForward);
            Assert.That(changed.Crosswalk, Is.EqualTo(EquipmentChoice.Auto));
            Assert.That(changed.StopSign, Is.EqualTo(EquipmentChoice.Off));

            Set(new MouthEdit { RoadId = _road });
            Set(new MouthEdit { RoadId = _road, LeavesForward = true });
            Assert.That(Network.JunctionEdits, Is.Empty);
        }

        [Test]
        public void Mouth_OfAnotherPlaceIsRefused()
        {
            int far = AddFrom(City, 45);
            AssertRefused(EditError.NotFound, () => Editor.SetMouths(new[]
            {
                (_place, new MouthEdit { RoadId = _road, Crosswalk = EquipmentChoice.Off }),
                (End(far).Id, new MouthEdit { RoadId = _road, Crosswalk = EquipmentChoice.Off }),
            }));
        }

        [Test]
        public void Clear_RemovesEverythingOfThePlace()
        {
            Editor.SetJunctionControl(_place, JunctionControl.None);
            Set(new MouthEdit { RoadId = _road, Crosswalk = EquipmentChoice.On });
            Assert.That(Network.JunctionEdits, Has.Count.EqualTo(1));

            Assert.That(Editor.ClearJunctionEdits(new[] { _place }).ChangedRoadIds, Does.Contain(_road));
            Assert.That(Network.JunctionEdits, Is.Empty);
        }

        private void Set(MouthEdit edit) => Assert.That(Editor.SetMouths(new[] { (_place, edit) }).Success);
    }
}
