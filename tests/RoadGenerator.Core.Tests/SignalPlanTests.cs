using System;
using System.Linq;
using NUnit.Framework;

namespace RoadGenerator.Core.Tests
{
    /// <summary>番の分け方と、色が続く秒数。</summary>
    public class SignalPlanTests : SignalFixture
    {
        private const SignalLight Green = SignalLight.Green;
        private const SignalLight Yellow = SignalLight.Yellow;
        private const SignalLight Red = SignalLight.Red;
        private const SignalLight Flashing = SignalLight.FlashingGreen;

        [TestCase(City, 19, 4)]
        [TestCase(Avenue, 15, 8)]
        public void Cross(string main, double walk, double flash)
        {
            int first = AddThrough(main, 90);
            int second = AddThrough(City, 0);
            Junction junction = FindOne();
            SignalPlan plan = SignalPlan.Create(junction);
            int[] mainMouths = MouthsOn(junction, first);
            int[] otherMouths = MouthsOn(junction, second);

            Assert.That(plan.Phases, Has.Count.EqualTo(2));
            Assert.That((plan.Yellow, plan.AllRed, plan.Cycle), Is.EqualTo((3.0, 2.0, 75.0)));
            Assert.That(plan.Phases.Select(phase => phase.IsMain), Is.EqualTo(new[] { true, false }));
            Assert.That(plan.Phases.Select(phase => phase.Green), Is.EqualTo(new[] { 40.0, 25.0 }));
            Assert.That(plan.Phases[0].Mouths, Is.EquivalentTo(mainMouths));
            Assert.That(plan.Phases[0].Crosswalks, Is.EquivalentTo(otherMouths));
            Assert.That(plan.Phases[1].Mouths, Is.EquivalentTo(otherMouths));
            Assert.That(plan.Phases[1].Crosswalks, Is.EquivalentTo(mainMouths));
            foreach (int mouth in mainMouths)
            {
                AssertRuns(second => plan.CarAt(mouth, second), (Green, 40), (Yellow, 3), (Red, 32));
                AssertRuns(
                    second => plan.WalkAt(mouth, second), (Red, 45), (Green, walk), (Flashing, flash), (Red, 7));
            }

            foreach (int mouth in otherMouths)
            {
                AssertRuns(second => plan.CarAt(mouth, second), (Red, 45), (Green, 25), (Yellow, 3), (Red, 2));
                AssertRuns(second => plan.WalkAt(mouth, second), (Green, 34), (Flashing, 4), (Red, 37));
            }

            void AssertRuns(Func<double, SignalLight> lightAt, params (SignalLight, double)[] expected) =>
                Assert.That(Runs(lightAt, 75), Is.EqualTo(expected));
        }

        [Test]
        public void Extra_LengthensOnlyTheMainGreen()
        {
            int main = AddThrough(City, 90);
            AddThrough(City, 0);
            Junction junction = FindOne();
            SignalPlan plan = SignalPlan.Create(junction);
            int mouth = MouthsOn(junction, main)[0];
            int other = Enumerable.Range(0, 4).Except(MouthsOn(junction, main)).First();

            Assert.That(
                Runs(second => plan.CarAt(mouth, second, 10), 85),
                Is.EqualTo(new[] { (Green, 50.0), (Yellow, 3.0), (Red, 32.0) }));
            Assert.That(
                Runs(second => plan.WalkAt(other, second, 10), 85),
                Is.EqualTo(new[] { (Green, 44.0), (Flashing, 4.0), (Red, 37.0) }));
        }

        [Test]
        public void Fork_HasTwoPhases()
        {
            int main = AddThrough(City, 90);
            int branch = AddFrom(City, 0);
            Junction junction = FindOne();
            SignalPlan plan = SignalPlan.Create(junction);

            Assert.That(plan.Phases, Has.Count.EqualTo(2));
            Assert.That(plan.Phases[0].Mouths, Is.EquivalentTo(MouthsOn(junction, main)));
            Assert.That(plan.Phases[0].Crosswalks, Is.EquivalentTo(MouthsOn(junction, branch)));
            Assert.That(plan.Phases[1].Mouths, Is.EquivalentTo(MouthsOn(junction, branch)));
            Assert.That(plan.Phases[1].Crosswalks, Is.EquivalentTo(MouthsOn(junction, main)));
        }

        [Test]
        public void FacingEnds_ShareAPhase()
        {
            AddEnds((City, 0), (City, 90), (City, 175), (City, 270));
            SignalPlan plan = SignalPlan.Create(Signal());

            Assert.That(plan.Phases, Has.Count.EqualTo(2));
            Assert.That(plan.Phases.Select(phase => phase.Mouths.Count), Is.All.EqualTo(2));
            Assert.That(plan.Phases.Select(phase => Math.Abs(phase.Mouths[0] - phase.Mouths[1])), Is.All.EqualTo(2));
        }

        [Test]
        public void ThreeEnds_GiveTheMainPairOnePhase()
        {
            AddEnds((City, 0), (City, 120), (City, 240));
            Junction junction = Signal();
            SignalPlan plan = SignalPlan.Create(junction);

            Assert.That(plan.Phases.Select(phase => phase.Mouths.Count), Is.EqualTo(new[] { 2, 1 }));
            Assert.That(plan.Phases[0].Mouths.Select(i => junction.Mouths[i].IsMain), Is.All.True);
        }

        [Test]
        public void FiveEnds_GoClockwise_AfterTheMainPair()
        {
            AddEnds((City, 10), (City, 82), (City, 154), (City, 226), (City, 298));
            Junction junction = Signal();
            SignalPlan plan = SignalPlan.Create(junction);
            int first = Enumerable.Range(0, 5).First(i => junction.Mouths[i].IsMain);

            Assert.That(plan.Phases, Has.Count.EqualTo(4));
            Assert.That(plan.Phases[0].Mouths.Select(i => junction.Mouths[i].IsMain), Is.All.True);
            int[] rest = plan.Phases.Skip(1).Select(phase => phase.Mouths.Single()).ToArray();
            Assert.That(rest.Select(i => (i - first + 5) % 5), Is.Ordered);
        }

        [Test]
        public void MergedForks_OpenOneBranchAtATime()
        {
            int main = AddThrough(City, 90);
            int first = Add(City, (0, 0, 0), (0, 0, 100));
            int second = Add(City, (18, 0, 0), (18, 0, 100));
            Junction junction = FindOne();
            SignalPlan plan = SignalPlan.Create(junction);

            Assert.That(junction.Mouths, Has.Count.EqualTo(4));
            Assert.That(plan.Phases, Has.Count.EqualTo(3));
            Assert.That(plan.Phases[0].Mouths, Is.EquivalentTo(MouthsOn(junction, main)));
            for (double at = 0; at < plan.Cycle; at += 0.5)
            {
                Assert.That(
                    new[] { main, first, second }.Count(
                        road => MouthsOn(junction, road).Any(mouth => plan.CarAt(mouth, at) != Red)),
                    Is.LessThanOrEqualTo(1), $"{at}秒");
            }
        }

        [Test]
        public void LoopEnds_DoNotShareAPhase()
        {
            // 1本の道路の両端が、同じ所へ直角に集まる。通り抜ける道路ではないので、一緒に青にしない。
            int loop = Add(City, (0, 0, 0), (0, 0, 150), (150, 0, 150), (150, 0, 0), (0, 0, 0));
            int other = AddFrom(Avenue, 180);
            int last = AddFrom(Avenue, 270);
            Junction junction = Signal();
            SignalPlan plan = SignalPlan.Create(junction);
            int[] ends = MouthsOn(junction, loop);

            Assert.That(ends, Has.Length.EqualTo(2));
            Assert.That(plan.Phases.Any(phase => ends.All(phase.Mouths.Contains)), Is.False);
            Assert.That(junction.RoadIds, Is.SupersetOf(new[] { loop, other, last }));
        }

        [Test]
        public void OneWayBranch_LeavesTheMainCrossingToWalkers()
        {
            int main = AddThrough(City, 90);
            int branch = AddFrom(OneWay, 0);
            Junction junction = Signal();
            SignalPlan plan = SignalPlan.Create(junction);
            int outlet = MouthsOn(junction, branch).Single();

            Assert.That(plan.Phases, Has.Count.EqualTo(2));
            Assert.That(plan.Phases[1].Mouths, Is.Empty);
            Assert.That(plan.Phases[1].Crosswalks, Is.EquivalentTo(MouthsOn(junction, main)));
            Assert.That(Runs(at => plan.CarAt(outlet, at), 58), Is.EqualTo(new[] { (SignalLight.Off, 58.0) }));

            // 主40＋黄3＋赤2、歩行者だけの番は 点滅4＋5＋2 とすべて赤2。
            Assert.That(plan.Phases[1].Green, Is.EqualTo(11));
            Assert.That(plan.Cycle, Is.EqualTo(58));
            Assert.That(
                Runs(at => plan.WalkAt(MouthsOn(junction, main)[0], at), plan.Cycle),
                Is.EqualTo(new[] { (Red, 45.0), (Green, 5.0), (Flashing, 4.0), (Red, 4.0) }));
        }

        [Test]
        public void ThroughRoadAlone_HasACarPhaseAndAWalkPhase()
        {
            // 短い枝道は、交差点の中に入って口にならない。
            AddThrough(City, 90);
            AddFrom(Residential, 0, 3.8);
            SignalPlan plan = SignalPlan.Create(Signal());

            Assert.That(plan.Phases.Select(phase => phase.Mouths.Count), Is.EqualTo(new[] { 2, 0 }));
            Assert.That(plan.Phases.Select(phase => phase.Crosswalks.Count), Is.EqualTo(new[] { 0, 2 }));
        }

        [Test]
        public void WideRoad_LengthensTheGreenOfItsWalkers()
        {
            int main = AddThrough(Wide, 90);
            AddThrough(City, 0);
            Assert.That(OtherGreen(Signal()), Is.EqualTo(28));
            Assert.That(OtherGreen(Signal(new SignalEdit { OtherGreen = 10 })), Is.EqualTo(28));

            Junction junction = FindOne();
            Assert.That(SignalPlan.Create(junction).Phases[1].ShortestGreen, Is.EqualTo(28));
            Assert.That(IsExtended(junction), Is.EqualTo(new[] { false, true }));
            Assert.That(IsExtended(Signal(new SignalEdit { OtherGreen = 28 })), Is.All.False);
            Signal(new SignalEdit { OtherGreen = 10 });
            RoadEditing.SetEquipment(
                Editor, MouthsOn(junction, main).Select(mouth => junction.Mouths[mouth]), EquipmentKind.Crosswalk,
                EquipmentChoice.Off);

            Assert.That(OtherGreen(FindOne()), Is.EqualTo(10));
            Assert.That(SignalPlan.Create(FindOne()).Phases[1].ShortestGreen, Is.Zero);

            bool[] IsExtended(Junction item) =>
                SignalPlan.Create(item).Phases.Select(phase => phase.IsExtended).ToArray();

            double OtherGreen(Junction item) => SignalPlan.Create(item).Phases[1].Green;
        }

        [Test]
        public void ChosenSeconds_AreUsed()
        {
            AddThrough(City, 90);
            AddThrough(City, 0);
            SignalPlan plan = SignalPlan.Create(
                Signal(new SignalEdit { MainGreen = 50, OtherGreen = 30.5, Yellow = 4, AllRed = 1.5 }));

            Assert.That(plan.Phases.Select(phase => phase.Green), Is.EqualTo(new[] { 50.0, 30.5 }));
            Assert.That((plan.Yellow, plan.AllRed, plan.Cycle), Is.EqualTo((4.0, 1.5, 91.5)));
        }

        [TestCase(double.NaN)]
        [TestCase(-5)]
        [TestCase(double.PositiveInfinity)]
        public void BrokenSavedSeconds_BecomeAutomatic(double value)
        {
            AddThrough(City, 90);
            AddThrough(City, 0);
            Signal(new SignalEdit { MainGreen = 50 });
            SignalEdit saved = Network.JunctionEdits.Single().Signal;
            saved.MainGreen = saved.OtherGreen = saved.Yellow = saved.AllRed = value;

            Assert.That(SignalPlan.Create(FindOne()).Cycle, Is.EqualTo(75));
        }

        [Test]
        public void OtherControls_HaveNoPlan()
        {
            AddThrough(Rural, 90);
            AddFrom(Rural, 0);
            Assert.That(FindOne().Control, Is.EqualTo(JunctionControl.Stop));
            Assert.That(SignalPlan.Create(FindOne()), Is.Null);
            Editor.SetJunctionControl(FindOne().Id, JunctionControl.None);
            Assert.That(SignalPlan.Create(FindOne()), Is.Null);
        }

        [Test]
        public void MissingCrosswalk_IsOff()
        {
            AddThrough(Rural, 90);
            AddThrough(Rural, 0);
            Junction junction = Signal();
            Assert.That(junction.Mouths[0].Layout.Equipment.HasCrosswalk, Is.False);
            Assert.That(SignalPlan.Create(junction).WalkAt(0, 1), Is.EqualTo(SignalLight.Off));
        }

        [Test]
        public void RandomJunctions_NeverOpenTwoPhases([Range(0, 5)] int part)
        {
            var random = new Random(400 + part);
            string[] types = { City, Avenue, Rural, Residential, OneWay, Wide };
            int count = 0;
            while (count < 100)
            {
                Use(new RoadNetwork());
                double angle = random.Next(40);
                for (int i = random.Next(3, 6); i > 0 && angle < 330; i--)
                {
                    string type = types[random.Next(types.Length)];
                    if (random.Next(3) == 0)
                    {
                        AddThrough(type, angle % 180);
                    }
                    else
                    {
                        AddFrom(type, angle);
                    }

                    angle += random.Next(40, 110);
                }

                if (FindAll().Count != 1)
                {
                    continue;
                }

                Junction junction = Signal();
                SignalPlan plan = SignalPlan.Create(junction);
                if (plan == null)
                {
                    Assert.That(junction.Mouths.All(mouth => mouth.Layout.EntryLanes.Count == 0));
                    continue;
                }

                count++;
                Check(junction, plan);
            }
        }

        private static void Check(Junction junction, SignalPlan plan)
        {
            int[] mouths = Enumerable.Range(0, junction.Mouths.Count).ToArray();
            var walked = new bool[mouths.Length];
            for (double at = 0; at < plan.Cycle; at += 0.5)
            {
                int[] cars = mouths.Where(i => plan.CarAt(i, at) is Green or Yellow).ToArray();
                int[] walkers = mouths.Where(i => plan.WalkAt(i, at) is Green or Flashing).ToArray();
                int open = plan.Phases.Count(
                    phase => cars.Any(phase.Mouths.Contains) || walkers.Any(phase.Crosswalks.Contains));
                Assert.That(open, Is.LessThanOrEqualTo(1), $"{at}秒");
                Assert.That(walkers.Intersect(cars), Is.Empty);
                foreach (int mouth in mouths)
                {
                    walked[mouth] |= plan.WalkAt(mouth, at) == Green;
                }
            }

            foreach (int mouth in mouths)
            {
                MouthLayout layout = junction.Mouths[mouth].Layout;
                Assert.That(walked[mouth], Is.EqualTo(layout.Equipment.HasCrosswalk));
                Assert.That(plan.CarAt(mouth, 0) == SignalLight.Off, Is.EqualTo(layout.EntryLanes.Count == 0));
            }
        }
    }
}
