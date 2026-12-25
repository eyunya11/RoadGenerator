using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace RoadGenerator.Core.Tests
{
    /// <summary>横断歩道、停止線、「止まれ」の文字の場所と、それに合わせた口の位置。</summary>
    public class MouthLayoutTests : JunctionFixture
    {
        private const double Half = 3.5;

        [TestCase(City, City, 6.5, 12.5, 13.25)]
        [TestCase(Avenue, City, 6.5, 12.5, 13.25)]
        [TestCase(City, Avenue, 10.75, 16.75, 18.32)]
        [TestCase(City, Residential, null, null, 6.12)]
        [TestCase(Residential, City, null, 5.5, 7.62)]
        [TestCase(Rural, Narrow, null, null, 3.62)]
        [TestCase(Narrow, Rural, null, 5.5, 6.25)]
        [TestCase(Residential, Residential, null, null, null)]
        public void Cross(string type, string other, double? crosswalk, double? stopLine, double? mouthAt)
        {
            int road = AddThrough(type, 0);
            AddThrough(other, 90);
            Junction junction = FindOne();
            JunctionMouth[] mouths = junction.Mouths.Where(mouth => mouth.RoadId == road).ToArray();

            Assert.That(mouths, Has.Length.EqualTo(2));
            foreach (JunctionMouth mouth in mouths)
            {
                MouthLayout layout = mouth.Layout;
                Assert.That(layout.Equipment.HasCrosswalk, Is.EqualTo(crosswalk != null));
                Assert.That(layout.Equipment.HasStopLine, Is.EqualTo(stopLine != null));
                Assert.That(layout.IsReduced, Is.False);
                Assert.That(layout.CrosswalkWidth, Is.EqualTo(crosswalk == null ? 0 : 4));
                if (crosswalk != null)
                {
                    Assert.That(Out(mouth, layout.CrosswalkStartAt(Half)), Is.EqualTo(crosswalk).Within(0.01));
                    Assert.That(Out(mouth, layout.CrosswalkStartAt(-Half)), Is.EqualTo(crosswalk).Within(0.01));
                }

                if (stopLine != null)
                {
                    Assert.That(Out(mouth, layout.StopLineStart), Is.EqualTo(stopLine).Within(0.01));
                    Assert.That(Out(mouth, layout.StopLineEnd), Is.EqualTo(stopLine + 0.45).Within(0.01));
                }

                if (mouthAt != null)
                {
                    Assert.That(Out(mouth, mouth.Distance), Is.EqualTo(mouthAt).Within(0.01));
                }
            }
        }

        [TestCase(60, 30)]
        [TestCase(120, -30)]
        [TestCase(75, 15)]
        [TestCase(40, 30)]
        public void SlantedCrosswalk_FollowsTheOtherRoad_UpToALimit(double degrees, double slant)
        {
            int road = AddThrough(City, 0);
            AddThrough(City, degrees);
            JunctionMouth mouth = FindOne().Mouths.Single(item => item.RoadId == road && item.LeavesForward);
            MouthLayout layout = mouth.Layout;
            double left = Out(mouth, layout.CrosswalkStartAt(Half));
            double right = Out(mouth, layout.CrosswalkStartAt(-Half));

            // 右の縁では、交わる道路が近づいてくる分だけ遠くなる。
            Assert.That(right - left, Is.EqualTo(2 * Half * Math.Tan(slant * Math.PI / 180)).Within(0.01));
            Assert.That(
                Out(mouth, layout.StopLineStart), Is.EqualTo(Math.Max(left, right) + 4 + 2).Within(0.01));

            // 交わる道路の車道の縁から、道路に沿って3 m以上離れる。
            double shift = Half * Math.Cos(degrees * Math.PI / 180) / Math.Sin(degrees * Math.PI / 180);
            double edge = Half / Math.Sin(degrees * Math.PI / 180);
            Assert.That(right - (edge + shift), Is.GreaterThanOrEqualTo(3 - 0.01));
            Assert.That(left - (edge - shift), Is.GreaterThanOrEqualTo(3 - 0.01));
            if (Math.Abs(degrees - 90) < 25)
            {
                Assert.That(Math.Min(right - (edge + shift), left - (edge - shift)), Is.EqualTo(3).Within(0.01));
            }
        }

        [Test]
        public void SideRoad_LeansTheCrosswalkOfTheMainRoad()
        {
            int main = AddThrough(City, 0);
            AddFrom(Rural, 60);
            Junction junction = FindOne();
            Assert.That(junction.Control, Is.EqualTo(JunctionControl.Signal));
            JunctionMouth mouth = junction.Mouths.Single(item => item.RoadId == main && item.LeavesForward);
            Assert.That(
                mouth.Layout.CrosswalkStartAt(-Half) - mouth.Layout.CrosswalkStartAt(Half),
                Is.EqualTo(2 * Half * Math.Tan(Math.PI / 6)).Within(0.01));
        }

        [TestCase(City, 3.5, 0.5)]
        [TestCase(Residential, 2, 0)]
        [TestCase(Narrow, 1.5, -1.5)]
        public void EntryLanes_AreOnTheLeftOfTheDriver(string type, double outer, double inner)
        {
            // 帯の幅は種類から読む。ここでは、左右のどちらに、中央からどこまで引くかを確かめる。
            AddThrough(Avenue, 90);
            int road = AddThrough(type, 0);
            JunctionMouth[] mouths = FindOne().Mouths.Where(item => item.RoadId == road).ToArray();
            (double Left, double Right) forward = mouths.Single(m => m.LeavesForward).Layout.EntryLanes.Single();
            (double Left, double Right) back = mouths.Single(m => !m.LeavesForward).Layout.EntryLanes.Single();

            Assert.That(forward.Right, Is.EqualTo(-back.Left).Within(1e-9));
            Assert.That(forward.Left, Is.EqualTo(-back.Right).Within(1e-9));
            Assert.That(-forward.Right, Is.LessThanOrEqualTo(outer + 1e-9).And.GreaterThan(outer - 0.6));
            Assert.That(-forward.Left, Is.EqualTo(type == City ? 0 : inner).Within(1e-9));
        }

        [Test]
        public void NoCenterLine_MakesTheCrosswalkNarrow()
        {
            RoadType walk = TestRoads.Type(Residential);
            walk.Id = "walk";
            walk.Ground.Bands.Insert(0, new SectionBand { Kind = BandKind.Sidewalk, Width = 2 });
            walk.Ground.Bands.Add(new SectionBand { Kind = BandKind.Sidewalk, Width = 2 });

            Types = new RoadTypeLibrary(StandardRoadTypes.All.Append(walk).ToArray());
            Use(new RoadNetwork());
            AddThrough(City, 90);
            int road = AddThrough("walk", 0);
            MouthLayout layout = FindOne().Mouths.First(mouth => mouth.RoadId == road).Layout;
            Assert.That(layout.Equipment.HasCrosswalk);
            Assert.That(layout.CrosswalkWidth, Is.EqualTo(3));
        }

        [TestCase(RangeKind.CenterLine, JunctionControl.Stop)]
        [TestCase(RangeKind.NoSidewalk, JunctionControl.Signal)]
        public void Ranges_ChangeTheEquipment(RangeKind kind, JunctionControl expected)
        {
            int road = AddThrough(City, 0);
            AddThrough(City, 90);
            Editor.AddRange(road, new RoadRange { Start = 0, End = 200, Kind = kind, Style = LineStyle.None });
            Junction junction = FindOne();
            Assert.That(junction.Control, Is.EqualTo(expected));
            Assert.That(
                junction.Mouths.Where(mouth => mouth.RoadId == road).Select(mouth => mouth.Layout.Equipment.HasCrosswalk),
                Is.All.EqualTo(kind == RangeKind.CenterLine));
        }

        [Test]
        public void ShortRoads_LoseTheirEquipmentInOrder()
        {
            // 文字だけが入らない。
            MouthLayout layout = ShortEnd(Residential, City, 15);
            Assert.That((layout.Equipment.HasStopLine, layout.TextStart, layout.IsReduced), Is.EqualTo((true, (double?)null, true)));
            Assert.That(layout.Equipment.HasStopSign);

            layout = ShortEnd(Residential, City, 18);
            Assert.That(layout.TextStart, Is.Not.Null);
            Assert.That(layout.IsReduced, Is.False);

            // 横断歩道が入らないので、停止線が前へ出る。
            layout = ShortEnd(City, City, 12);
            Assert.That((layout.Equipment.HasCrosswalk, layout.Equipment.HasStopLine), Is.EqualTo((false, true)));
            Assert.That(layout.StopLineStart - 100, Is.EqualTo(5.5).Within(0.01));
            Assert.That(layout.IsReduced);

            layout = ShortEnd(City, City, 5.8);
            Assert.That((layout.Equipment.HasCrosswalk, layout.Equipment.HasStopLine), Is.EqualTo((false, false)));
            Assert.That(layout.IsReduced);
        }

        [Test]
        public void Text_StartsBeforeTheStopLine_AndNeedsRoomToTheNextMouth()
        {
            JunctionMouth[] mouths = Between(City, Residential, 60);
            Assert.That(mouths[0].Layout.TextStart, Is.EqualTo(7.95).Within(0.01));
            Assert.That(mouths[1].Layout.TextStart, Is.EqualTo(60 - 7.95).Within(0.01));

            mouths = Between(City, Residential, 24);
            Assert.That(mouths.Select(mouth => mouth.Layout.TextStart), Is.All.Null);
            Assert.That(mouths.All(mouth => mouth.Layout.IsReduced));
        }

        [Test]
        public void Text_FromBothEndsOfANarrowRoad_DoesNotOverlap([Values(30, 40)] double length)
        {
            Assert.That(
                Between(Rural, Narrow, length).Select(mouth => mouth.Layout.TextStart != null),
                Is.All.EqualTo(length > 35));
        }

        [Test]
        public void MouthEdits_AreUsed()
        {
            int road = AddThrough(City, 0);
            AddThrough(City, 90);
            int place = Network.Crossings.Single().Id;
            Editor.SetMouths(new[]
            {
                (place, new MouthEdit { RoadId = road, LeavesForward = true, Crosswalk = EquipmentChoice.Off }),
            });
            JunctionMouth[] mouths = FindOne().Mouths.Where(mouth => mouth.RoadId == road).ToArray();
            JunctionMouth changed = mouths.Single(mouth => mouth.LeavesForward);
            Assert.That(changed.Layout.Equipment.HasCrosswalk, Is.False);
            Assert.That(Out(changed, changed.Layout.StopLineStart), Is.EqualTo(5.5).Within(0.01));
            Assert.That(mouths.Single(mouth => !mouth.LeavesForward).Layout.Equipment.HasCrosswalk);
        }

        [Test]
        public void MergedJunctions_UseTheEditOfTheSmallerNumber_AndGetThemBack()
        {
            Add(City, (-200, 0, 0), (200, 0, 0));
            Add(City, (0, 0, -100), (0, 0, 100));
            int second = Add(City, (60, 0, -100), (60, 0, 100));
            int[] places = Network.Crossings.OrderBy(crossing => crossing.Id).Select(crossing => crossing.Id).ToArray();
            Editor.SetJunctionControl(places[1], JunctionControl.None);
            Editor.SetJunctionControl(places[0], JunctionControl.Stop);
            Editor.SetMouths(new[]
            {
                (places[1], new MouthEdit { RoadId = second, LeavesForward = true, StopLine = EquipmentChoice.On }),
            });
            Assert.That(Controls(), Is.EqualTo(new[] { JunctionControl.Stop, JunctionControl.None }));

            Shift(-46);
            Assert.That(Controls(), Is.EqualTo(new[] { JunctionControl.Stop }));
            Assert.That(HasLine());
            Shift(46);
            Assert.That(Controls(), Is.EqualTo(new[] { JunctionControl.Stop, JunctionControl.None }));
            Assert.That(HasLine());

            JunctionControl[] Controls() => FindAll().Select(junction => junction.Control).ToArray();

            bool HasLine() => FindAll().SelectMany(junction => junction.Mouths)
                .Single(mouth => mouth.RoadId == second && mouth.LeavesForward).Layout.Equipment.HasStopLine;

            void Shift(double x) => Editor.MovePoints(
                new[] { RoadPointId.Node(Start(second).Id), RoadPointId.Node(End(second).Id) }, new Vec3(x, 0, 0));
        }

        [TestCase(26, City, 1)]
        [TestCase(28, City, 2)]
        [TestCase(26, Residential, 2)]
        public void StopLines_WidenWhatIsMerged(double gap, string type, int count)
        {
            Add(City, (-100, 0, 0), (200, 0, 0));
            Add(type, (0, 0, -100), (0, 0, 100));
            Add(type, (gap, 0, -100), (gap, 0, 100));
            Assert.That(FindAll(), Has.Count.EqualTo(count));
        }

        [Test]
        public void RoadThatTurnsBackOnItself_CanStillBeBuilt(
            [Values(0, 1e-4, 1e-3, 2e-3, 5e-3, 0.01, 0.02, 0.05, 0.2)] double shift, [Values(0, 37)] double degrees)
        {
            foreach (double back in new[] { 20.0, 50, 80 })
            {
                Use(new RoadNetwork());
                double angle = degrees * Math.PI / 180;
                (double, double, double) Turn(double x, double z) => (
                    x * Math.Cos(angle) + z * Math.Sin(angle), 0, z * Math.Cos(angle) - x * Math.Sin(angle));
                Add(City, Turn(0, 0), Turn(0, 100), Turn(shift, back));
                foreach (Junction junction in FindAll())
                {
                    foreach (JunctionMouth mouth in junction.Mouths)
                    {
                        Assert.That(double.IsFinite(mouth.Distance));
                        Assert.That(double.IsFinite(mouth.Layout.StopLineStart));
                    }

                    Assert.That(
                        () => JunctionMeshBuilder.Build(Index, junction, MeshQuality.Realistic), Throws.Nothing, $"{back} m");
                }
            }
        }

        /// <summary>平行な2本を結ぶ道路の、両方の口。始点側から。</summary>
        private JunctionMouth[] Between(string type, string sideType, double gap)
        {
            Use(new RoadNetwork());
            Add(type, (-100, 0, 0), (100, 0, 0));
            Add(type, (-100, 0, gap), (100, 0, gap));
            int side = Add(sideType, (0, 0, 0), (0, 0, gap));
            JunctionMouth[] mouths = FindAll().SelectMany(junction => junction.Mouths)
                .Where(mouth => mouth.RoadId == side).OrderBy(mouth => mouth.Distance).ToArray();
            Assert.That(mouths, Has.Length.EqualTo(2));
            return mouths;
        }

        /// <summary>交わりを <paramref name="length"/> だけ越えて終わる道路の、短いほうの口。</summary>
        private MouthLayout ShortEnd(string type, string other, double length)
        {
            Use(new RoadNetwork());
            AddThrough(other, 0);
            int road = Add(type, (-100, 0, 0), (length, 0, 0));
            return FindOne().Mouths.Single(mouth => mouth.RoadId == road && mouth.LeavesForward).Layout;
        }

        /// <summary>原点を通る長さ200 mの道路で、原点からどれだけ外にあるか。</summary>
        private static double Out(JunctionMouth mouth, double distance) =>
            mouth.LeavesForward ? distance - 100 : 100 - distance;
    }
}
