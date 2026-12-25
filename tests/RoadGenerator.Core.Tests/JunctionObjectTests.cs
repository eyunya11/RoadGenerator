using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace RoadGenerator.Core.Tests
{
    public class JunctionObjectTests : JunctionFixture
    {
        private const double Post = 0.65;

        [Test]
        public void StopSigns_StandLeftOfTheCarsThatEnter()
        {
            AddThrough(City, 90);
            AddThrough(Residential, 0);
            Junction junction = FindOne();
            IReadOnlyList<JunctionObject> signs = Place(junction);

            Assert.That(signs, Has.Count.EqualTo(2));
            foreach (JunctionObject sign in signs)
            {
                // 住宅街は南北。北から来る車は南を向くので、左は東。
                int north = Math.Sign(sign.Position.Z);
                double mouth = junction.Mouths.Where(item => !item.IsMain).Select(FromOrigin).First();
                Assert.That(sign.Kind, Is.EqualTo(JunctionObjectKind.StopSign));
                Assert.That(sign.Position.X, Is.EqualTo(north * (2 + Post)).Within(1e-6));
                Assert.That(sign.Position.Z, Is.EqualTo(north * mouth).Within(1e-6));
                Assert.That((sign.Facing - new Vec2(0, north)).Length, Is.LessThan(1e-9));
            }

            Assert.That(signs.Sum(sign => sign.Position.Z), Is.EqualTo(0).Within(1e-6));
        }

        [Test]
        public void WithASidewalk_TheyStandOnIt()
        {
            AddThrough(City, 90);
            AddThrough(City, 0);
            Assert.That(Place(FindOne()), Is.Empty);

            Assert.That(Editor.SetJunctionControl(FindOne().Id, JunctionControl.Stop).Success);
            Junction junction = FindOne();
            IReadOnlyList<JunctionObject> signs = Place(junction);

            // 車道の端は中心から3.5 mで、2 %下がっている。
            double height = TestRoads.Type(City).Ground.SidewalkHeight - 0.07;
            Assert.That(signs, Is.Not.Empty);
            Assert.That(signs.Select(sign => sign.Position.Y), Is.All.EqualTo(height).Within(0.01));
            Assert.That(signs.Count, Is.EqualTo(junction.Mouths.Count(mouth => mouth.Layout.Equipment.HasStopSign)));
        }

        [TestCase(JunctionControl.Signal)]
        [TestCase(JunctionControl.None)]
        public void OtherControls_HaveNone(JunctionControl control)
        {
            AddThrough(City, 90);
            AddThrough(Residential, 0);
            Assert.That(Editor.SetJunctionControl(FindOne().Id, control).Success);

            Assert.That(Place(FindOne()), Is.Empty);
        }

        [Test]
        public void WithoutObjects_ThereAreNone()
        {
            AddThrough(City, 90);
            AddThrough(Residential, 0);

            Assert.That(JunctionObjects.Place(FindOne(), new MeshQuality { Objects = false }), Is.Empty);
        }

        [Test]
        public void SameShape_IsTheSameOnlyWithTheSameEquipment()
        {
            AddThrough(City, 90);
            AddThrough(Residential, 0);
            Junction before = FindOne();
            Assert.That(before.HasSameShape(FindOne()));

            JunctionMouth mouth = before.Mouths.First(item => !item.IsMain);
            Assert.That(Editor.SetMouths(new[]
            {
                (mouth.PlaceId, new MouthEdit
                {
                    RoadId = mouth.RoadId, LeavesForward = mouth.LeavesForward, StopSign = EquipmentChoice.Off,
                }),
            }).Success);
            Junction withoutText = FindOne();
            Assert.That(before.HasSameShape(withoutText), Is.False);

            Editor.ClearJunctionEdits(before.PlaceIds);
            Assert.That(before.HasSameShape(FindOne()));
        }

        [Test]
        public void OnASlope_TheyFollowTheRoad()
        {
            AddThrough(City, 90);
            Add(Residential, (0, -5, -100), (0, 5, 100));

            foreach (JunctionObject sign in Place(FindOne()))
            {
                double road = Index.Shape(Network.Roads[1].Id).Plan.Nearest(sign.Position.Plan).Distance;
                Assert.That(
                    sign.Position.Y, Is.EqualTo(Index.Shape(Network.Roads[1].Id).PointAt(road).Position.Y).Within(0.1));
            }
        }

        private static IReadOnlyList<JunctionObject> Place(Junction junction) =>
            JunctionObjects.Place(junction, MeshQuality.Realistic);
    }
}
