using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace RoadGenerator.Core.Tests
{
    public class MeetingFinderTests : NetworkFixture
    {
        [Test]
        public void SquareCross_MeetsOnce()
        {
            RoadMeeting meeting = Find(
                Add(City, (0, 0, -50), (0, 0, 50)), Add(City, (-50, 0, 0), (50, 0, 0))).Single();

            Assert.That(meeting.FirstDistance, Is.EqualTo(50).Within(1e-3));
            Assert.That(meeting.SecondDistance, Is.EqualTo(50).Within(1e-3));
            Assert.That(meeting.Position.Length, Is.EqualTo(0).Within(1e-3));
            Assert.That(meeting.Angle, Is.EqualTo(Math.PI / 2).Within(1e-6));
        }

        [TestCase(60)]
        [TestCase(120)]
        public void Angle_IsTheSmallerOne(double degrees)
        {
            double angle = degrees * Math.PI / 180;
            (double x, double z) = (Math.Sin(angle) * 50, Math.Cos(angle) * 50);
            RoadMeeting meeting = Find(
                Add(City, (0, 0, -50), (0, 0, 50)), Add(City, (-x, 0, -z), (x, 0, z))).Single();

            Assert.That(meeting.Angle, Is.EqualTo(Math.PI / 3).Within(1e-6));
        }

        [Test]
        public void Wave_MeetsALineThreeTimes_OnBothRoads()
        {
            int wave = Add(City, (0, 0, -20), (60, 0, 60), (120, 0, -60), (180, 0, 20));
            int line = Add(City, (-20, 0, 0), (200, 0, 0));
            IReadOnlyList<RoadMeeting> meetings = Find(wave, line);

            Assert.That(meetings, Has.Count.EqualTo(3));
            Assert.That(meetings.Select(meeting => meeting.FirstDistance), Is.Ordered);
            foreach (RoadMeeting meeting in meetings)
            {
                Assert.That((Shape(wave).Plan.PointAt(meeting.FirstDistance).Position - meeting.Position).Length, Is.LessThan(1e-3));
                Assert.That((Shape(line).Plan.PointAt(meeting.SecondDistance).Position - meeting.Position).Length, Is.LessThan(1e-3));
            }
        }

        [Test]
        public void ParallelAndDistantRoads_DoNotMeet()
        {
            int road = Add(City, (0, 0, 0), (100, 0, 0));
            Assert.That(Find(road, Add(City, (0, 0, 20), (100, 0, 20))), Is.Empty);
            Assert.That(Find(road, Add(City, (500, 0, 0), (600, 0, 100))), Is.Empty);
        }

        [Test]
        public void Loop_MeetsItselfOnce()
        {
            int loop = Add(City, (-60, 0, 0), (100, 0, 0), (100, 0, 100), (0, 0, 100), (0, 0, -60));
            RoadMeeting meeting = Find(loop, loop).Single();

            Assert.That(meeting.Position.Length, Is.EqualTo(0).Within(1e-3));
            Assert.That(meeting.FirstDistance, Is.EqualTo(60).Within(1e-3));
            Assert.That(meeting.SecondDistance, Is.EqualTo(Shape(loop).Length - 60).Within(1e-3));
        }

        [Test]
        public void StraightSlope_DoesNotMeetItself()
        {
            int road = Add(City, (-100, 0.5, 59.4), (100, 0.5, -19.4));
            for (int i = 0; i < 40; i++)
            {
                SetHeights(road, (60 + i, 1.5), (120 + 0.7 * i, -0.3));
                Assert.That(Find(road, road), Is.Empty, $"{i}");
            }
        }

        [Test]
        public void SameLine_IsNotAMeeting()
        {
            int first = Add(City, (-100, 0, 59.4), (100, 0, -19.4));
            int second = Add(Rural, (-60, 0, 43.64), (60, 0, -3.64));
            Assert.That(Find(first, second), Is.Empty);
        }

        [Test]
        public void ConnectedEnds_AreNotMeetings()
        {
            int host = Add(City, (0, 0, 0), (100, 0, 0));
            int side = Add(Rural, (50, 0, 0), (50, 0, 80));
            int next = Add(Rural, (100, 0, 0), (100, 0, 80));

            Assert.That(Start(side).OnRoadId, Is.EqualTo(host));
            Assert.That(Find(host, side), Is.Empty);
            Assert.That(Find(host, next), Is.Empty);
        }

        private IReadOnlyList<RoadMeeting> Find(int first, int second) =>
            MeetingFinder.Find(new RoadIndex(Network, Types), first, second);
    }
}
