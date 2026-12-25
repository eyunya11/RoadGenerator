using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace RoadGenerator.Core.Tests
{
    public class StopTextTests : JunctionFixture
    {
        private const double Letter = 2.4;
        private const double Step = 3.4;

        /// <summary>今の道路網から、毎回作り直す。</summary>
        private new RoadIndex Index => new RoadIndex(Network, Types);

        [TestCase(1, -1.75)]
        [TestCase(-1, 1.75)]
        public void Letters_StandInTheirFrames(int sign, double center)
        {
            int road = Add(City, (0, 0, 0), (0, 0, 100));
            IReadOnlyList<RoadMark> marks = StopText.Create(Index.Shape(road), 50, sign, center);
            var letters = new List<RoadMark>[] { new List<RoadMark>(), new List<RoadMark>(), new List<RoadMark>() };
            foreach (RoadMark mark in marks)
            {
                double[] along = mark.Corners.Select(corner => (corner.Z - 50) * sign).ToArray();
                int letter = (int)Math.Floor(along.Average() / Step);
                Assert.That(along.Min(), Is.GreaterThanOrEqualTo(letter * Step - 1e-6));
                Assert.That(along.Max(), Is.LessThanOrEqualTo(letter * Step + Letter + 1e-6));

                // 北へ進む道路の左は西。
                Assert.That(mark.Corners.All(corner => Math.Abs(-corner.X - center) <= 0.4 + 1e-6));
                Assert.That(mark.Surface, Is.EqualTo(SurfaceKind.WhiteLine));
                letters[letter].Add(mark);
            }

            // どの文字も、枠の端から端まで使う。
            for (int i = 0; i < 3; i++)
            {
                double[] along = letters[i].SelectMany(mark => mark.Corners).Select(c => (c.Z - 50) * sign).ToArray();
                double[] across = letters[i].SelectMany(mark => mark.Corners).Select(corner => corner.X).ToArray();
                Assert.That(along.Max() - along.Min(), Is.EqualTo(Letter).Within(0.15), $"{i}");
                Assert.That(across.Max() - across.Min(), Is.EqualTo(0.8).Within(0.1), $"{i}");
            }

            // いちばん交差点に近い「止」は、手前の端に、幅いっぱいの横の線がある。
            Assert.That(letters[0].Any(mark =>
                mark.Corners.Max(c => c.X) - mark.Corners.Min(c => c.X) > 0.75
                && mark.Corners.Min(c => (c.Z - 50) * sign) > Letter - 0.35));
        }

        [Test]
        public void OppositeWays_ArePointSymmetric()
        {
            int road = Add(City, (0, 0, 0), (0, 0, 100));
            IReadOnlyList<RoadMark> up = StopText.Create(Index.Shape(road), 50, -1, 1.75);
            IReadOnlyList<RoadMark> down = StopText.Create(Index.Shape(road), 50, 1, -1.75);
            Assert.That(up, Has.Count.EqualTo(down.Count));
            for (int i = 0; i < up.Count; i++)
            {
                for (int k = 0; k < 4; k++)
                {
                    Vec2 turned = new Vec2(-up[i].Corners[k].X, 100 - up[i].Corners[k].Z);
                    Assert.That((turned - down[i].Corners[k]).Length, Is.LessThan(1e-9));
                }
            }
        }

        [Test]
        public void TextAcrossTheMouth_IsWhole()
        {
            int main = AddThrough(Rural, 0);
            AddThrough(Rural, 90);
            Junction junction = FindOne();
            JunctionMouth mouth = junction.Mouths.First(item => item.Layout.TextStart != null);
            double start = Math.Abs(mouth.Layout.TextStart.Value - 100);
            double edge = Math.Abs(mouth.Distance - 100);
            Assert.That(start, Is.LessThan(edge));
            Assert.That(start + 9.2, Is.GreaterThan(edge));

            int count = junction.Mouths.Count(item => item.Layout.TextStart != null);
            var silent = new MeshQuality { RoadText = false };
            double written = White(MeshQuality.Realistic) - White(silent);

            var far = new RoadExtras(
                Array.Empty<RoadGap>(), StopText.Create(Index.Shape(main), 40, 1, -1.75));
            double single = Area(far) - Area(RoadExtras.None);
            Assert.That(single, Is.GreaterThan(2));
            Assert.That(written, Is.EqualTo(count * single).Within(count * single * 0.01));

            double Area(RoadExtras extras) => MeshAssert.TopArea(
                RoadMeshBuilder.Build(
                    Index.Shape(main), Types.Find(Rural), Array.Empty<RoadRange>(), MeshQuality.Realistic, extras),
                SurfaceKind.WhiteLine);

            double White(MeshQuality quality) =>
                MeshAssert.TopArea(JunctionMeshBuilder.Build(Index, junction, quality), SurfaceKind.WhiteLine)
                + Network.Roads.Sum(road => MeshAssert.TopArea(
                    RoadMeshBuilder.Build(
                        Index.Shape(road.Id), Types.Find(Rural), road.Ranges, quality, Index.ExtrasOf(road.Id)),
                    SurfaceKind.WhiteLine));
        }

        [Test]
        public void EachEntryLane_HasItsText()
        {
            int side = AddThrough(Avenue, 0);
            AddThrough(Avenue, 90);
            Editor.SetJunctionControl(Network.Crossings.Single().Id, JunctionControl.Stop);
            Junction junction = FindOne();
            int road = junction.Mouths.First(item => item.Layout.TextStart != null).RoadId;
            int mouths = junction.Mouths.Count(item => item.RoadId == road);
            int perText = StopText.Create(Index.Shape(side), 40, 1, 0).Count;
            Assert.That(Index.ExtrasOf(road).Texts, Has.Count.EqualTo(mouths * 2 * perText));
        }

        [Test]
        public void Text_FollowsTheQuality()
        {
            Assert.That(MeshQuality.Realistic.RoadText && MeshQuality.Simple.RoadText);
            Assert.That(MeshQuality.Realistic.AtLevel(1).RoadText || MeshQuality.Collision.RoadText, Is.False);

            AddThrough(Rural, 0);
            AddThrough(Rural, 90);
            Junction junction = FindOne();
            int all = JunctionMarks.Create(junction, MeshQuality.Realistic).Count;
            int far = JunctionMarks.Create(junction, MeshQuality.Realistic.AtLevel(1)).Count;
            Assert.That(far, Is.Positive.And.LessThan(all));
        }

        [Test]
        public void Text_StopsBeforeACrosswalk()
        {
            int main = AddThrough(Rural, 0);
            AddThrough(Rural, 90);
            JunctionMouth mouth = FindOne().Mouths.First(item => item.Layout.TextStart != null);
            int sign = mouth.LeavesForward ? 1 : -1;
            Assert.That(Editor.AddCrosswalk(mouth.RoadId, mouth.Distance + sign * 7).Success);
            JunctionMouth after = FindOne().Mouths.Single(
                item => item.RoadId == mouth.RoadId && item.LeavesForward == mouth.LeavesForward);
            Assert.That(after.Layout.TextStart, Is.Null);
            Assert.That(after.Layout.IsReduced);
        }
    }
}
