using System;
using System.Linq;
using NUnit.Framework;

namespace RoadGenerator.Core.Tests
{
    /// <summary>信号の色を読む窓口。</summary>
    public class RoadSignalsTests : SignalFixture
    {
        private const double Hour = 3600;
        private const SignalLight Green = SignalLight.Green;
        private const SignalLight Red = SignalLight.Red;

        private int _road;
        private int _other;
        private Junction _junction;
        private RoadSignals _signals;

        [SetUp]
        public void AddCross()
        {
            _road = AddThrough(City, 90);
            _other = AddThrough(City, 0);
            _junction = FindOne();
            _signals = new RoadSignals(Index);
        }

        private int[] Main => MouthsOn(_junction, _road);

        private int[] Others => MouthsOn(_junction, _other);

        /// <summary>再生中は毎フレーム、すべての灯器の色を読む。</summary>
        [TestCase(43200)]
        [TestCase(7200)]
        public void ReadingTheLights_DoesNotUseMemory(double seconds)
        {
            _signals.SetTimeOfDay(seconds);
            Read();
            long before = GC.GetAllocatedBytesForCurrentThread();
            Read();
            Assert.That(GC.GetAllocatedBytesForCurrentThread() - before, Is.Zero);

            void Read()
            {
                for (int i = 0; i < 1000; i++)
                {
                    _signals.CarAt(_junction.Id, i % 4);
                    _signals.WalkAt(_junction.Id, i % 4);
                }
            }
        }

        [Test]
        public void WithoutTime_StartsAtNoon_AndNeverFlashes()
        {
            var day = new SignalDay(SignalPlan.Create(_junction), _junction, SignalNeighbors.OffsetOf(Index, _junction));
            Assert.That(day.FlashesAtNight);
            for (int i = 0; i < 13 * 60; i++)
            {
                AssertSame(12 * Hour + i * 61, false);
                _signals.Advance(61);
            }

            _signals.SetTimeOfDay(2 * Hour);
            AssertSame(2 * Hour, true);
            _signals.Advance(500);
            Assert.That(_signals.Seconds, Is.EqualTo(2 * Hour));

            void AssertSame(double time, bool night)
            {
                for (int mouth = 0; mouth < 4; mouth++)
                {
                    Assert.That(_signals.CarAt(_junction.Id, mouth), Is.EqualTo(day.CarAt(mouth, time, night)));
                    Assert.That(_signals.WalkAt(_junction.Id, mouth), Is.EqualTo(day.WalkAt(mouth, time, night)));
                }
            }
        }

        [Test]
        public void Ids_AreOnlySignals()
        {
            AddOtherCross(Rural);
            _signals.Refresh(new RoadIndex(Network, Types));
            Assert.That(_signals.JunctionIds, Is.EqualTo(new[] { _junction.Id }));
        }

        [Test]
        public void Unknown_IsOff()
        {
            Assert.That(_signals.CarAt(999, 0), Is.EqualTo(SignalLight.Off));
            Assert.That(_signals.WalkAt(999, 0), Is.EqualTo(SignalLight.Off));
            Assert.That(_signals.CarAt(_junction.Id, 9), Is.EqualTo(SignalLight.Off));
            Assert.That(_signals.CarAt(_junction.Id, -1), Is.EqualTo(SignalLight.Off));
            Assert.That(_signals.HoldGreen(999, 0), Is.False);
            Assert.That(_signals.HoldGreen(_junction.Id, 9), Is.False);
            Assert.That(_signals.HoldRed(999), Is.False);
            Assert.DoesNotThrow(() => _signals.Release(999));
        }

        [Test]
        public void Hold_WinsOverTheTime()
        {
            foreach (double time in new[] { 12 * Hour, 12 * Hour + 50, 3 * Hour })
            {
                _signals.SetTimeOfDay(time);
                Assert.That(_signals.HoldGreen(_junction.Id, Others[0]));
                AssertCars(Others, Green);
                AssertCars(Main, Red);
                AssertWalks(Main, Green);
                AssertWalks(Others, Red);

                Assert.That(_signals.HoldRed(_junction.Id));
                AssertCars(Main.Concat(Others).ToArray(), Red);
                AssertWalks(Main.Concat(Others).ToArray(), Red);
            }

            _signals.Release(_junction.Id);
            AssertCars(Main, SignalLight.FlashingYellow);
            AssertWalks(Main, SignalLight.Off);
        }

        [Test]
        public void HoldGreen_NeedsAnEntry()
        {
            Use(new RoadNetwork());
            AddThrough(City, 90);
            int branch = AddFrom(OneWay, 0);
            _junction = Signal();
            _signals.Refresh(Index);

            Assert.That(_signals.HoldGreen(_junction.Id, MouthsOn(_junction, branch).Single()), Is.False);
        }

        [Test]
        public void EditedElsewhere_KeepsTheHold()
        {
            _signals.HoldGreen(_junction.Id, Others[0]);
            AddOtherCross(City);
            _signals.Refresh(new RoadIndex(Network, Types));

            AssertCars(Others, Green);
            Assert.That(_signals.JunctionIds, Has.Count.EqualTo(2));
        }

        [Test]
        public void MergedJunction_KeepsTheHoldOfItsMouth()
        {
            _signals.HoldGreen(_junction.Id, Others[0]);
            Add(City, (18, 0, 0), (18, 0, 100));
            _junction = FindOne();
            _signals.Refresh(Index);

            AssertCars(Others, Green);
            AssertCars(Main, Red);
            _signals.Release(_junction.Id);
            _signals.SetTimeOfDay(3 * Hour);
            AssertCars(Main, SignalLight.FlashingYellow);
        }

        [Test]
        public void RemovedMouth_ReleasesTheHold()
        {
            _signals.SetTimeOfDay(3 * Hour);
            _signals.HoldGreen(_junction.Id, Others[0]);
            Editor.RemoveRoad(_other);
            Add(City, (0, 0, 0), (0, 0, 100));
            _junction = FindOne();
            _signals.Refresh(Index);

            AssertCars(Main, SignalLight.FlashingYellow);
        }

        [Test]
        public void ChangedSeconds_AreUsedAfterRefresh()
        {
            Assert.That(_signals.CarAt(_junction.Id, 0), Is.Not.EqualTo(SignalLight.Off));
            Editor.SetJunctionControl(_junction.Id, JunctionControl.None);
            FindAll();
            _signals.Refresh(Index);
            Assert.That(_signals.CarAt(_junction.Id, 0), Is.EqualTo(SignalLight.Off));
            Assert.That(_signals.JunctionIds, Is.Empty);
        }

        [TestCase(Green, true, true)]
        [TestCase(SignalLight.Yellow, true, true)]
        [TestCase(Red, true, true)]
        [TestCase(SignalLight.Off, false, false)]
        [TestCase(SignalLight.FlashingGreen, true, false)]
        [TestCase(SignalLight.FlashingYellow, true, false)]
        [TestCase(SignalLight.FlashingRed, true, false)]
        public void IsLit_BlinksOncePerSecond(SignalLight light, bool first, bool second)
        {
            foreach (double at in new[] { 0.0, 7, 86399, -3 })
            {
                Assert.That(RoadSignals.IsLit(light, at + 0.1), Is.EqualTo(first));
                Assert.That(RoadSignals.IsLit(light, at + 0.6), Is.EqualTo(second));
            }
        }

        private void AddOtherCross(string type)
        {
            Add(type, (450, 0, 0), (550, 0, 0));
            Add(type, (500, 0, -50), (500, 0, 50));
        }

        private void AssertCars(int[] mouths, SignalLight light) =>
            Assert.That(mouths.Select(mouth => _signals.CarAt(_junction.Id, mouth)), Is.All.EqualTo(light));

        private void AssertWalks(int[] mouths, SignalLight light) =>
            Assert.That(mouths.Select(mouth => _signals.WalkAt(_junction.Id, mouth)), Is.All.EqualTo(light));
    }
}
