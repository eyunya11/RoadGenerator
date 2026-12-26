using System.Linq;
using NUnit.Framework;

namespace RoadGenerator.Core.Tests
{
    /// <summary>近い信号を、一緒に青にする量。</summary>
    public class SignalNeighborTests : SignalFixture
    {
        private int _avenue;

        /// <summary>大通りに、始点から指定した距離で街の道を交わらせる。</summary>
        private Junction[] AddCrosses(params double[] distances)
        {
            _avenue = Add(Avenue, (0, 0, 0), (1000, 0, 0));
            foreach (double distance in distances)
            {
                Add(City, (distance, 0, -60), (distance, 0, 60));
            }

            Junction[] junctions = FindAll().OrderBy(junction => junction.Position.X).ToArray();
            Assert.That(junctions, Has.Length.EqualTo(distances.Length));
            return junctions;
        }

        private double[] Offsets() => FindAll().OrderBy(junction => junction.Position.X)
            .Select(junction => SignalNeighbors.OffsetOf(Index, junction)).ToArray();

        [Test]
        public void NearSignals_ShareTheirOffset()
        {
            AddCrosses(200, 300, 400);
            double[] offsets = Offsets();

            Assert.That(offsets.Distinct().Count(), Is.EqualTo(1));
            Assert.That(offsets[0], Is.InRange(0, 74));
            Assert.That(offsets[0] % 1, Is.Zero);
        }

        [Test]
        public void ChangedSeconds_LeaveTheGroup()
        {
            Junction[] junctions = AddCrosses(200, 300, 400);
            double before = Offsets()[0];
            Editor.SetSignal(junctions[2].Id, new SignalEdit { MainGreen = 55 });
            double[] offsets = Offsets();

            Assert.That(offsets[0], Is.EqualTo(before));
            Assert.That(offsets[1], Is.EqualTo(before));
            Assert.That(offsets[2], Is.Not.EqualTo(before));
        }

        [Test]
        public void FarSignals_AreSeparate()
        {
            AddCrosses(200, 300, 460);
            double[] offsets = Offsets();

            Assert.That(offsets[1], Is.EqualTo(offsets[0]));
            Assert.That(offsets[2], Is.Not.EqualTo(offsets[0]));
        }

        [Test]
        public void SideRoad_DoesNotJoinThem()
        {
            // 100 m離れた2本の大通りを、街の道がつなぐ。
            Add(Avenue, (-200, 0, 0), (200, 0, 0));
            Add(Avenue, (-200, 0, 100), (200, 0, 100));
            Add(City, (0, 0, -100), (0, 0, 200));
            double[] offsets = Offsets();

            Assert.That(offsets, Has.Length.EqualTo(2));
            Assert.That(offsets[0], Is.Not.EqualTo(offsets[1]));
        }

        [Test]
        public void FarRoads_ChangeNothing()
        {
            AddCrosses(200, 300, 400);
            double[] before = Offsets();
            Add(City, (0, 0, 900), (100, 0, 900));
            Add(City, (50, 0, 850), (50, 0, 950));

            Assert.That(Offsets().Intersect(before), Is.EqualTo(before.Distinct()));
        }

        [Test]
        public void Nearest_IsMeasuredAlongTheRoad()
        {
            Junction[] junctions = AddCrosses(200, 300, 450.5);
            Assert.That(Nearest(junctions[0]), Is.EqualTo(100).Within(0.1));
            Assert.That(Nearest(junctions[1]), Is.EqualTo(100).Within(0.1));
            Assert.That(Nearest(junctions[2]), Is.Null);

            Editor.SetJunctionControl(junctions[0].Id, JunctionControl.Stop);
            FindAll();
            Assert.That(Nearest(Index.JunctionAt(junctions[1].Id)), Is.Null);
        }

        [Test]
        public void Nearest_SeesButtons()
        {
            Junction junction = AddCrosses(200).Single();
            Editor.AddCrosswalk(_avenue, 280);
            FindAll();
            Assert.That(Nearest(junction), Is.Null);

            Editor.SetCrosswalkButton(Network.Crosswalks.Single().Id, true);
            FindAll();
            Assert.That(Nearest(Index.JunctionAt(junction.Id)), Is.EqualTo(80).Within(0.1));
        }

        private double? Nearest(Junction junction) => SignalNeighbors.NearestWithin150(Index, junction);
    }
}
