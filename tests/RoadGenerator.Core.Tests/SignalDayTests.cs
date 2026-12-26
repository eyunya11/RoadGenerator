using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace RoadGenerator.Core.Tests
{
    /// <summary>1日の中の色の変わり方。</summary>
    public class SignalDayTests : SignalFixture
    {
        private const double Hour = 3600;
        private const double FullDay = 24 * Hour;
        private const SignalLight Green = SignalLight.Green;
        private const SignalLight Yellow = SignalLight.Yellow;
        private const SignalLight Red = SignalLight.Red;

        private static readonly HashSet<(SignalLight, SignalLight)> Allowed = new HashSet<(SignalLight, SignalLight)>
        {
            (Green, Yellow), (Yellow, Red), (Red, Green),
            (Red, SignalLight.FlashingYellow), (Red, SignalLight.FlashingRed),
            (SignalLight.FlashingYellow, Yellow), (SignalLight.FlashingRed, Red),
        };

        // 1周が75秒（余り0）、105秒（余り90）、76.5秒。
        [TestCase(2, 0, false)]
        [TestCase(3, 0, false)]
        [TestCase(2, 41.5, false)]
        [TestCase(2, 0, true)]
        [TestCase(3, 0, true)]
        [TestCase(2, 41.5, true)]
        public void WholeDay_KeepsTheOrder(int phases, double green, bool night)
        {
            AddThrough(City, 90);
            AddFrom(City, 0);
            if (phases == 3)
            {
                Add(City, (18, 0, 0), (18, 0, 100));
            }

            Junction junction = Signal(new SignalEdit { MainGreen = green });
            SignalPlan plan = SignalPlan.Create(junction);
            Assert.That(plan.Phases, Has.Count.EqualTo(phases));
            var day = new SignalDay(plan, junction, 37);
            int[] mouths = plan.Phases.Select(phase => phase.Mouths[0]).ToArray();
            SignalLight[] before = null;
            for (int i = 0; i < (FullDay + 300) * 4; i++)
            {
                double time = i / 4.0;
                SignalLight[] now = mouths.Select(mouth => day.CarAt(mouth, time, night)).ToArray();
                if (now.Count(light => light is Green or Yellow) > 1)
                {
                    Assert.Fail($"{time}秒に、2つの番が一緒に青か黄になる");
                }

                for (int j = 0; before != null && j < now.Length; j++)
                {
                    if (now[j] != before[j] && !Allowed.Contains((before[j], now[j])))
                    {
                        Assert.Fail($"{time}秒に、{before[j]} から {now[j]} へ飛ぶ");
                    }
                }

                before = now;
            }
        }

        [Test]
        public void Leftover_LengthensTheLastMainGreen()
        {
            AddThrough(City, 90);
            AddFrom(City, 0);
            Add(City, (18, 0, 0), (18, 0, 100));
            Junction junction = Signal();
            SignalPlan plan = SignalPlan.Create(junction);
            var day = new SignalDay(plan, junction, 10);
            int main = plan.Phases[0].Mouths[0];
            double last = 5 * Hour + 10 + 821 * 105;

            // 1周105秒が822回で、90秒余る。
            Assert.That(day.CarAt(main, last, false), Is.EqualTo(Green));
            Assert.That(day.CarAt(main, last + 129.9, false), Is.EqualTo(Green));
            Assert.That(day.CarAt(main, last + 130, false), Is.EqualTo(Yellow));
            Assert.That(day.CarAt(main, last + 105 + 89.9, false), Is.EqualTo(Red));
            Assert.That(day.CarAt(main, last + 105 + 90, false), Is.EqualTo(Green));
        }

        [Test]
        public void Night_FlashesBetweenAllReds()
        {
            Junction junction = Cross(City);
            SignalPlan plan = SignalPlan.Create(junction);
            var day = new SignalDay(plan, junction, 20);
            int main = plan.Phases[0].Mouths[0];
            int other = plan.Phases[1].Mouths[0];
            double start = day.NightStart;
            double end = day.NightEnd;

            Assert.That(day.FlashesAtNight);
            Assert.That(end, Is.EqualTo(5 * Hour + 20));
            Assert.That(Cars(start - 0.1), Is.EqualTo((Red, Red)));
            foreach (double time in new[] { start, 0, 3 * Hour, end - 5.1 })
            {
                Assert.That(Cars(time), Is.EqualTo((SignalLight.FlashingYellow, SignalLight.FlashingRed)));
                Assert.That(day.WalkAt(main, time, true), Is.EqualTo(SignalLight.Off));
            }

            Assert.That(Cars(end - 4.9), Is.EqualTo((Yellow, Red)));
            Assert.That(Cars(end - 1.9), Is.EqualTo((Red, Red)));
            Assert.That(Cars(end), Is.EqualTo((Green, Red)));
            Assert.That(day.WalkAt(other, end, true), Is.EqualTo(Green));
            Assert.That(day.WalkAt(other, end - 3, true), Is.EqualTo(Red));
            Assert.That(day.CarAt(main, 3 * Hour, false), Is.Not.EqualTo(SignalLight.FlashingYellow));

            (SignalLight, SignalLight) Cars(double time) => (day.CarAt(main, time, true), day.CarAt(other, time, true));
        }

        [Test]
        public void Time_WrapsBothWays()
        {
            Junction junction = Cross(City);
            var day = new SignalDay(SignalPlan.Create(junction), junction, 20);
            foreach (double time in new[] { 100.0, 40000, 86000 })
            {
                Assert.That(day.CarAt(0, time - FullDay, true), Is.EqualTo(day.CarAt(0, time, true)));
                Assert.That(day.CarAt(0, time + 3 * FullDay, true), Is.EqualTo(day.CarAt(0, time, true)));
            }
        }

        [Test]
        public void Flashing_IsAutomatic_OnNarrowRoadsOnly()
        {
            Assert.That(DayOf(Cross(City)).FlashesAtNight);
            Assert.That(DayOf(Signal(new SignalEdit { Night = EquipmentChoice.Off })).FlashesAtNight, Is.False);

            Use(new RoadNetwork());
            Assert.That(DayOf(Cross(Avenue)).FlashesAtNight, Is.False);
            Assert.That(DayOf(Signal(new SignalEdit { Night = EquipmentChoice.On })).FlashesAtNight);
        }

        [Test]
        public void AutomaticStart_IsSpreadOverAnHour()
        {
            var starts = new List<double>();
            for (int i = 0; i < 60; i++)
            {
                double x = i * 300;
                Add(City, (x - 50, 0, 0), (x + 50, 0, 0));
                Add(City, (x, 0, -50), (x, 0, 50));
            }

            IReadOnlyList<Junction> junctions = FindAll();
            Assert.That(junctions, Has.Count.EqualTo(60));
            starts.AddRange(junctions.Select(junction => DayOf(junction).NightStart));
            Assert.That(starts, Is.All.InRange(23 * Hour, 23 * Hour + 59 * 60));
            Assert.That(starts.Select(start => start % 60), Is.All.Zero);
            Assert.That(starts.GroupBy(start => start).Max(same => same.Count()), Is.LessThanOrEqualTo(6));
        }

        [Test]
        public void ChosenHours_AreUsed()
        {
            Cross(City);
            SignalDay day = DayOf(Signal(new SignalEdit { NightStart = 1, NightEnd = 4.5 }));
            Assert.That(IsFlashing(day, 0.9), Is.False);
            Assert.That(IsFlashing(day, 1.01));
            Assert.That(IsFlashing(day, 4.4));
            Assert.That(IsFlashing(day, 4.6), Is.False);
            Assert.That(IsFlashing(day, 23.5), Is.False);

            // 0時は24と書く。
            day = DayOf(Signal(new SignalEdit { NightStart = 24, NightEnd = 3 }));
            Assert.That(IsFlashing(day, 23.9), Is.False);
            Assert.That(IsFlashing(day, 0.1));
        }

        [Test]
        public void AlmostNoDay_FlashesAlways()
        {
            Cross(City);
            SignalDay day = DayOf(Signal(new SignalEdit { NightStart = 23, NightEnd = 23 - 10 / Hour }));
            for (double hour = 0; hour < 24; hour += 0.01)
            {
                Assert.That(IsFlashing(day, hour), $"{hour}時");
            }
        }

        [Test]
        public void SameStartAndEnd_DoNotFlash()
        {
            Cross(City);
            SignalDay day = DayOf(Signal(new SignalEdit { NightStart = 5 }));
            Assert.That(day.FlashesAtNight, Is.False);
            Assert.That(IsFlashing(day, 3), Is.False);
        }

        private Junction Cross(string main)
        {
            AddThrough(main, 90);
            AddThrough(City, 0);
            return Signal();
        }

        private static SignalDay DayOf(Junction junction) =>
            new SignalDay(SignalPlan.Create(junction), junction, 30);

        private static bool IsFlashing(SignalDay day, double hour) => Enumerable.Range(0, 4).All(mouth =>
            day.CarAt(mouth, hour * Hour, true) is SignalLight.FlashingYellow or SignalLight.FlashingRed);
    }
}
