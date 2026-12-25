using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace RoadGenerator.Core.Tests
{
    public class JunctionFinderTests : JunctionFixture
    {
        [TestCase(City, City, 90, 12.57, 12.57, 0.01)]
        [TestCase(Avenue, City, 90, 12.57, 18.32, 0.01)]
        [TestCase(City, Residential, 90, 6.12, 7.62, 0.01)]
        [TestCase(Rural, Narrow, 90, 3.62, 5.62, 0.01)]
        [TestCase(City, City, 60, 19.5, 19.5, 0.05)]
        public void Mouths_AreAtTheEndOfTheCorners(
            string first, string second, double degrees, double firstMouth, double secondMouth, double within)
        {
            int a = AddThrough(first, 0);
            int b = AddThrough(second, degrees);
            Junction junction = FindOne();

            Assert.That(junction.Mouths, Has.Count.EqualTo(4));
            Assert.That(junction.Corners, Has.Count.EqualTo(4));
            Assert.That(junction.Corners.All(corner => !corner.IsCurve && !corner.IsShortened));
            Assert.That(MouthsOf(junction, a), Is.All.EqualTo(firstMouth).Within(within));
            Assert.That(MouthsOf(junction, b), Is.All.EqualTo(secondMouth).Within(within));
        }

        [Test]
        public void SideRoad_MakesThreeMouths()
        {
            int main = AddThrough(City, 0);
            int side = AddFrom(Residential, 90);
            Junction junction = FindOne();

            Assert.That(junction.Id, Is.EqualTo(Start(side).Id));
            Assert.That(junction.RoadIds, Is.EqualTo(new[] { main, side }));
            Assert.That(junction.Mouths.Select(mouth => mouth.RoadId), Is.EqualTo(new[] { main, side, main }));
            Assert.That(junction.Mouths.Select(mouth => mouth.IsMain), Is.EqualTo(new[] { true, false, true }));
            Assert.That(junction.Corners.Select(corner => corner.IsCurve), Is.EqualTo(new[] { false, false, true }));
            Assert.That(junction.Gaps.Single(item => item.RoadId == side).Gap.Start, Is.Zero);
        }

        [Test]
        public void TwoEnds_AreNotAJunction()
        {
            AddFrom(City, 0);
            AddFrom(Rural, 90);
            Assert.That(FindAll(), Is.Empty);
        }

        [Test]
        public void FiveEnds_GoClockwise_WhateverTheOrder()
        {
            double[] degrees = { 0, 72, 144, 216, 288 };
            foreach (int[] order in new[] { new[] { 0, 1, 2, 3, 4 }, new[] { 3, 0, 4, 2, 1 } })
            {
                Use(new RoadNetwork());
                var ids = new Dictionary<int, double>();
                foreach (int i in order)
                {
                    ids[AddFrom(i == 4 ? Residential : i % 2 == 0 ? City : Rural, degrees[i])] = degrees[i];
                }

                Junction junction = FindOne();
                Assert.That(junction.Mouths.Select(mouth => ids[mouth.RoadId]), Is.EqualTo(degrees));
                Assert.That(junction.Id, Is.EqualTo(Network.Nodes.Single(node => node.Position.Plan.Length < 0.01).Id));
            }
        }

        [Test]
        public void OnlyJunctionCrossings_AreUsed()
        {
            AddThrough(City, 0);
            AddThrough(City, 90);
            RoadCrossing crossing = Network.Crossings.Single();
            crossing.IsIgnored = true;
            Assert.That(FindAll(), Is.Empty);
            crossing.IsIgnored = false;
            crossing.Kind = CrossingKind.Separate;
            Assert.That(FindAll(), Is.Empty);
            crossing.Kind = CrossingKind.TooSharp;
            Assert.That(FindAll(), Is.Empty);
            crossing.Kind = CrossingKind.Junction;
            Assert.That(FindAll(), Has.Count.EqualTo(1));
        }

        [TestCase(16, 1)]
        [TestCase(60, 2)]
        public void CloseCrossings_BecomeOne(double gap, int count)
        {
            int avenue = AddThrough(Avenue, 0);
            Add(City, (-100, 0, 0), (100, 0, 0));
            Add(City, (-100, 0, gap), (100, 0, gap));
            IReadOnlyList<Junction> junctions = FindAll();

            Assert.That(junctions, Has.Count.EqualTo(count));
            Assert.That(junctions[0].Id, Is.EqualTo(Network.Crossings.Min(crossing => crossing.Id)));
            Assert.That(junctions[0].Mouths, Has.Count.EqualTo(count == 1 ? 6 : 4));
            Assert.That(junctions[0].PlaceIds, Has.Count.EqualTo(3 - count));
            Assert.That(Index.GapsOf(avenue), Has.Count.EqualTo(count));
        }

        [Test]
        public void StaggeredSideRoads_BecomeOne()
        {
            AddThrough(City, 0);
            Add(Residential, (0, 0, -4), (100, 0, -4));
            Add(Residential, (0, 0, 4), (-100, 0, 4));
            Assert.That(FindOne().Mouths, Has.Count.EqualTo(4));
        }

        [Test]
        public void ShortRoadBetweenTwoJunctions_IsSwallowed()
        {
            Add(City, (-100, 0, 0), (100, 0, 0));
            Add(City, (-100, 0, 14), (100, 0, 14));
            int link = Add(Residential, (0, 0, 0), (0, 0, 14));
            Junction junction = FindOne();

            Assert.That(junction.Mouths, Has.Count.EqualTo(4));
            Assert.That(junction.RoadIds, Does.Contain(link));
            RoadGap gap = Index.GapsOf(link).Single();
            Assert.That(gap.Start, Is.Zero);
            Assert.That(gap.End, Is.EqualTo(14).Within(1e-6));
        }

        [Test]
        public void StubBehindTheCrossing_IsNotAMouth()
        {
            AddThrough(City, 0);
            int stub = Add(City, (-100, 0, 0), (3, 0, 0));
            Junction junction = FindOne();
            Assert.That(junction.Mouths, Has.Count.EqualTo(3));
            Assert.That(Index.GapsOf(stub).Single().End, Is.EqualTo(103).Within(1e-6));
        }

        [Test]
        public void ShortRoad_GetsASmallerCorner()
        {
            AddThrough(City, 0);
            int road = Add(City, (-100, 0, 0), (8, 0, 0));
            Junction junction = FindOne();
            Assert.That(junction.Mouths, Has.Count.EqualTo(4));
            Assert.That(junction.Corners.Count(corner => corner.IsShortened), Is.EqualTo(2));
            Assert.That(Index.GapsOf(road).Single().End, Is.InRange(103.5, 107.5 + 1e-6));
        }

        [Test]
        public void WideRoadBesideANarrowOne_KeepsTheMouthsOutside()
        {
            AddFrom(Avenue, 0);
            AddFrom(City, 170);
            AddFrom(City, 60);
            Junction junction = FindOne();
            Assert.That(junction.Mouths, Has.Count.EqualTo(3));
            Assert.That(junction.Mouths.Select(mouth => mouth.Distance), Is.All.GreaterThanOrEqualTo(0.5));
        }

        [Test]
        public void ThreeRoadsThroughOnePoint_AreOneJunction()
        {
            AddThrough(City, 0);
            AddThrough(City, 60);
            AddThrough(Residential, 120);
            Assert.That(Network.Crossings, Has.Count.EqualTo(3));
            Assert.That(FindOne().Mouths, Has.Count.EqualTo(6));
        }

        [Test]
        public void Loop_KeepsItsLongWay()
        {
            int loop = Add(City, (-60, 0, 0), (100, 0, 0), (100, 0, 100), (0, 0, 100), (0, 0, -60));
            Junction junction = FindOne();
            Assert.That(junction.Mouths, Has.Count.EqualTo(4));
            Assert.That(Index.GapsOf(loop), Has.Count.EqualTo(2));
        }

        [Test]
        public void MissingRoad_IsIgnored()
        {
            AddThrough(City, 0);
            AddThrough(City, 90);
            Network.Crossings.Add(new RoadCrossing { Id = 900, FirstRoadId = 999, SecondRoadId = 1 });
            Assert.That(FindAll(), Has.Count.EqualTo(1));
        }

        [Test]
        public void Refresh_UpdatesTheOtherRoads()
        {
            int first = AddThrough(City, 0);
            int second = Add(City, (-100, 0, 0), (100, 0, 0));
            int third = Add(City, (-100, 0, 60), (100, 0, 60));
            var index = new RoadIndex(Network, Types);
            Assert.That(index.GapsOf(first), Has.Count.EqualTo(2));
            Assert.That(index.JunctionsOf(third).Single().Mouths, Has.Count.EqualTo(4));

            var selection = new RoadSelection();
            selection.SelectRoad(Network, second);
            index.Refresh(Editor.MovePoints(selection.AllPoints(Network), new Vec3(0, 0, 50)).ChangedRoadIds);
            Assert.That(index.GapsOf(first), Has.Count.EqualTo(1));
            Assert.That(index.JunctionsOf(third).Single().Mouths, Has.Count.EqualTo(6));

            // 端が集まる点に道路を足すと、ほかの道路は変わらなくても、交差点が変わる。
            Editor.AddRoad(Rural, new[] { new Vec3(100, 0, 60), new Vec3(200, 0, 60) });
            EditResult added = Editor.AddRoad(Rural, new[] { new Vec3(100, 0, 60), new Vec3(100, 0, 160) });
            index.Refresh(Network.Roads.Select(road => road.Id).Where(id => id != third));
            Assert.That(added.ChangedRoadIds, Does.Not.Contain(third));
            Assert.That(index.JunctionsOf(third), Has.Count.EqualTo(2));
        }

        [TestCase("type")]
        [TestCase("range")]
        [TestCase("other")]
        public void Refresh_KeepsMergedJunctionsTogether(string edit)
        {
            int main = Add(City, (-100, 0, 0), (100, 0, 0));
            Add(City, (-8, 0, -60), (-8, 0, 60));
            int side = Add(City, (8, 0, -60), (8, 0, 60));
            var index = new RoadIndex(Network, Types);
            Assert.That(index.JunctionsOf(main), Has.Count.EqualTo(1));

            EditResult result = edit == "type" ? Editor.SetType(side, Residential)
                : edit == "range" ? Editor.AddRange(side, new RoadRange { Start = 0, End = 10, Kind = RangeKind.NoSidewalk })
                : Editor.AddRoad(City, new[] { new Vec3(500, 0, 0), new Vec3(600, 0, 0) });
            index.Refresh(result.ChangedRoadIds);

            Assert.That(result.Success, result.Error.ToString());
            Assert.That(index.JunctionsOf(main).Select(junction => junction.PlaceIds), Is.EqualTo(
                new RoadIndex(Network, Types).JunctionsOf(main).Select(junction => junction.PlaceIds)));
        }

        [Test]
        public void RowOfCloseCrossings_IsOneJunctionFromEveryRoad()
        {
            var sides = new List<int>();
            int main = Add(City, (-50, 0, 0), (300, 0, 0));
            for (int i = 0; i < 12; i++)
            {
                sides.Add(Add(Residential, (10 * i, 0, -60), (10 * i, 0, 60)));
            }

            Junction junction = new RoadIndex(Network, Types).JunctionsOf(main).Single();
            Assert.That(junction.Mouths, Has.Count.EqualTo(26));
            foreach (int side in sides)
            {
                Assert.That(new RoadIndex(Network, Types).JunctionsOf(side).Single().PlaceIds, Is.EqualTo(junction.PlaceIds));
            }
        }
    }
}
