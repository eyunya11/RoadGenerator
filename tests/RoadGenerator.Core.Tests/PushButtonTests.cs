using System.Linq;
using NUnit.Framework;

namespace RoadGenerator.Core.Tests
{
    /// <summary>押しボタン式の横断歩道の動き。</summary>
    public class PushButtonTests : SignalFixture
    {
        private const double Noon = 12 * 3600;
        private const SignalLight Green = SignalLight.Green;
        private const SignalLight Yellow = SignalLight.Yellow;
        private const SignalLight Red = SignalLight.Red;
        private const SignalLight Flashing = SignalLight.FlashingGreen;

        private static readonly (SignalLight, SignalLight, double)[] OneTurn =
        {
            (Green, Red, 8), (Yellow, Red, 3), (Red, Red, 2), (Red, Green, 7), (Red, Flashing, 4), (Red, Red, 2),
        };

        private int _road;
        private int _button;
        private RoadSignals _signals;

        [SetUp]
        public void AddButton()
        {
            _road = Add(City, (0, 0, 0), (200, 0, 0));
            Editor.AddCrosswalk(_road, 100);
            _button = Network.Crosswalks.Single().Id;
            Editor.SetCrosswalkButton(_button, true);
            _signals = new RoadSignals(new RoadIndex(Network, Types));
            _signals.SetTimeOfDay(Noon);
        }

        [Test]
        public void Unpressed_StaysGreen()
        {
            Assert.That(_signals.ButtonIds, Is.EqualTo(new[] { _button }));
            AssertRuns(Noon, (Green, Red, 300));
            Assert.That(_signals.CarAtCrosswalk(999), Is.EqualTo(SignalLight.Off));
            Assert.That(_signals.WalkAtCrosswalk(999), Is.EqualTo(SignalLight.Off));
            Assert.That(_signals.Press(999), Is.False);
        }

        [Test]
        public void Pressed_OpensOnce()
        {
            Assert.That(_signals.Press(_button));
            AssertRuns(Noon, OneTurn.Append((Green, Red, 100.0)).ToArray());
        }

        [Test]
        public void PressedAcrossMidnight_FinishesTheSame()
        {
            const double Late = 23 * 3600 + 59 * 60 + 55;
            _signals.SetTimeOfDay(Late);
            Assert.That(_signals.Press(_button));
            AssertRuns(Late, OneTurn.Append((Green, Red, 60.0)).ToArray());
        }

        [Test]
        public void PressedSoonAfter_WaitsForTheCars()
        {
            _signals.Press(_button);
            Move(Noon, 26 + 10);
            Assert.That(_signals.CarAtCrosswalk(_button), Is.EqualTo(Green));
            Assert.That(_signals.Press(_button));
            AssertRuns(Noon + 36, (Green, Red, 30), (Yellow, Red, 3), (Red, Red, 2));
        }

        [Test]
        public void PressedAgain_ChangesNothing_UntilItFlashes()
        {
            _signals.Press(_button);
            foreach (double time in new[] { 4.0, 9, 12, 15 })
            {
                _signals.SetTimeOfDay(Noon + time);
                Assert.That(_signals.Press(_button), Is.False, $"{time}秒");
            }

            _signals.SetTimeOfDay(Noon + 21);
            Assert.That(_signals.WalkAtCrosswalk(_button), Is.EqualTo(Flashing));
            Assert.That(_signals.Press(_button));
            Assert.That(_signals.Press(_button), Is.False);
            AssertRuns(
                Noon + 21, (Red, Flashing, 3), (Red, Red, 2), (Green, Red, 40), (Yellow, Red, 3), (Red, Red, 2),
                (Red, Green, 7), (Red, Flashing, 4), (Red, Red, 2), (Green, Red, 100));
        }

        [TestCase(-3600)]
        [TestCase(3600)]
        [TestCase(40000)]
        [TestCase(-40000)]
        public void JumpedTime_ReturnsToNormal(double jump)
        {
            _signals.Press(_button);
            Move(Noon, 16);
            Assert.That(_signals.WalkAtCrosswalk(_button), Is.EqualTo(Green));
            _signals.SetTimeOfDay(Noon + jump);
            Assert.That(_signals.CarAtCrosswalk(_button), Is.EqualTo(Green));
            Assert.That(_signals.WalkAtCrosswalk(_button), Is.EqualTo(Red));

            Assert.That(_signals.Press(_button));
            AssertRuns(Noon + jump, OneTurn);
        }

        [TestCase(-0.05)]
        [TestCase(-3)]
        public void SmallStepBack_KeepsTheCrossingOpen(double step)
        {
            _signals.Press(_button);
            Move(Noon, 16);
            _signals.SetTimeOfDay(Noon + 16 + step);
            Assert.That(_signals.CarAtCrosswalk(_button), Is.EqualTo(Red));
            Assert.That(_signals.WalkAtCrosswalk(_button), Is.EqualTo(Green));

            AssertRuns(Noon + 16 + step, (Red, Green, 4), (Red, Flashing, 4), (Red, Red, 2), (Green, Red, 100));
        }

        [Test]
        public void PausedTime_HoldsTheLights()
        {
            _signals.Press(_button);
            Move(Noon, 9);
            for (int i = 0; i < 100; i++)
            {
                _signals.SetTimeOfDay(Noon + 9);
            }

            Assert.That(_signals.CarAtCrosswalk(_button), Is.EqualTo(Yellow));
        }

        [Test]
        public void EditedElsewhere_KeepsGoing()
        {
            _signals.Press(_button);
            Move(Noon, 12);
            Add(City, (0, 0, 900), (100, 0, 900));
            _signals.Refresh(new RoadIndex(Network, Types));
            AssertRuns(Noon + 12, (Red, Red, 1), (Red, Green, 7), (Red, Flashing, 4));
        }

        [Test]
        public void RemovedCrosswalk_IsForgotten()
        {
            _signals.Press(_button);
            Editor.SetCrosswalkButton(_button, false);
            _signals.Refresh(new RoadIndex(Network, Types));
            Assert.That(_signals.ButtonIds, Is.Empty);
            Assert.That(_signals.CarAtCrosswalk(_button), Is.EqualTo(SignalLight.Off));

            Editor.SetCrosswalkButton(_button, true);
            _signals.Refresh(new RoadIndex(Network, Types));
            AssertRuns(Noon, (Green, Red, 60));

            Editor.RemoveCrosswalk(_button);
            _signals.Refresh(new RoadIndex(Network, Types));
            Assert.That(_signals.CarAtCrosswalk(_button), Is.EqualTo(SignalLight.Off));
        }

        [Test]
        public void HiddenCrosswalk_HasNoSignal()
        {
            // 交差点が近くにできて、描かれなくなった横断歩道。
            Add(City, (100, 0, -60), (100, 0, 60));
            _signals.Refresh(new RoadIndex(Network, Types));
            Assert.That(_signals.ButtonIds, Is.Empty);
            Assert.That(_signals.CarAtCrosswalk(_button), Is.EqualTo(SignalLight.Off));
            Assert.That(_signals.Press(_button), Is.False);
        }

        private void Move(double from, double seconds)
        {
            for (double at = 0; at <= seconds; at += 0.5)
            {
                _signals.SetTimeOfDay((from + at) % 86400);
            }
        }

        private void AssertRuns(double from, params (SignalLight Car, SignalLight Walk, double Seconds)[] expected)
        {
            double at = 0;
            foreach ((SignalLight car, SignalLight walk, double seconds) in expected)
            {
                for (double end = at + seconds; at < end; at += 0.5)
                {
                    _signals.SetTimeOfDay((from + at + 86400) % 86400);
                    Assert.That(
                        (_signals.CarAtCrosswalk(_button), _signals.WalkAtCrosswalk(_button)), Is.EqualTo((car, walk)),
                        $"{at}秒");
                }
            }
        }
    }
}
