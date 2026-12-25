using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace RoadGenerator.Core.Tests
{
    /// <summary>設備を画面で選ぶときに使う、自動の結果と、まとめて変える操作。</summary>
    public class EquipmentChoiceTests : JunctionFixture
    {
        private static readonly EquipmentKind[] Kinds = (EquipmentKind[])Enum.GetValues(typeof(EquipmentKind));

        [Test]
        public void Automatic_StaysAfterTheChoices()
        {
            AddThrough(City, 90);
            AddThrough(Rural, 0);
            Junction junction = FindOne();
            Assert.That(junction.AutomaticControl, Is.EqualTo(JunctionControl.Signal));
            Assert.That(junction.ChosenControl, Is.EqualTo(JunctionControl.Auto));
            JunctionMouth mouth = junction.Mouths.First(item => item.RoadId == Network.Roads[0].Id);
            Assert.That(Kinds.Select(mouth.Automatic.Has), Is.EqualTo(new[] { true, true, false }));
            Assert.That(Kinds.Select(mouth.ChoiceOf), Is.All.EqualTo(EquipmentChoice.Auto));

            Choose(junction.Mouths, EquipmentKind.Crosswalk, EquipmentChoice.Off);
            Assert.That(RoadEditing.SetControl(Editor, FindOne(), JunctionControl.Stop).Success);
            junction = FindOne();
            Assert.That(junction.Control, Is.EqualTo(JunctionControl.Stop));
            Assert.That(junction.ChosenControl, Is.EqualTo(JunctionControl.Stop));
            Assert.That(junction.AutomaticControl, Is.EqualTo(JunctionControl.Signal));
            Assert.That(junction.Mouths.Select(item => item.ChoiceOf(EquipmentKind.Crosswalk)), Is.All.EqualTo(EquipmentChoice.Off));
            Assert.That(junction.Mouths.Any(item => item.Layout.Equipment.HasCrosswalk), Is.False);
            Assert.That(junction.Mouths.Any(item => item.Automatic.HasStopSign));
        }

        [Test]
        public void ChangingOneKind_KeepsTheOthers()
        {
            AddThrough(City, 90);
            AddThrough(Rural, 0);
            JunctionMouth first = FindOne().Mouths[0];
            Choose(new[] { first }, EquipmentKind.Crosswalk, EquipmentChoice.Off);
            Choose(new[] { FindOne().Mouths[0] }, EquipmentKind.StopLine, EquipmentChoice.Off);

            MouthEdit edit = Network.JunctionEdits.Single().Mouths.Single();
            Assert.That((edit.RoadId, edit.LeavesForward), Is.EqualTo((first.RoadId, first.LeavesForward)));
            Assert.That(Kinds.Select(edit.ChoiceOf), Is.EqualTo(
                new[] { EquipmentChoice.Off, EquipmentChoice.Off, EquipmentChoice.Auto }));

            Choose(FindOne().Mouths, EquipmentKind.StopLine, EquipmentChoice.Auto);
            Choose(FindOne().Mouths, EquipmentKind.Crosswalk, EquipmentChoice.Auto);
            Assert.That(Network.JunctionEdits, Is.Empty);
        }

        [Test]
        public void AutoControl_ClearsEveryPlaceOfTheJunction()
        {
            Add(City, (-100, 0, 0), (100, 0, 0));
            AddThrough(City, 0);
            Add(City, (8, 0, 0), (8, 0, 100));
            Junction junction = FindOne();
            Assert.That(junction.PlaceIds, Has.Count.GreaterThan(1));
            foreach (int id in junction.PlaceIds)
            {
                Assert.That(Editor.SetJunctionControl(id, JunctionControl.Stop).Success);
                Assert.That(FindIndex().JunctionAt(id).PlaceIds, Is.EqualTo(junction.PlaceIds));
            }

            Assert.That(RoadEditing.SetControl(Editor, junction, JunctionControl.Auto).Success);
            Assert.That(Network.JunctionEdits, Is.Empty);
            Assert.That(FindIndex().JunctionAt(999), Is.Null);
            Assert.That(FindIndex().JunctionAt(Start(Network.Roads[0].Id).Id), Is.Null, "道路の端");
        }

        [TestCase("3本")]
        [TestCase("枝道と通り抜け")]
        [TestCase("ずれた枝道")]
        public void EveryMouth_OfACrowdedPlace_CanBeChanged(string shape)
        {
            AddCrowded(shape);
            int count = FindOne().Mouths.Count;
            for (int i = 0; i < count; i++)
            {
                Choose(new[] { FindOne().Mouths[i] }, EquipmentKind.Crosswalk, EquipmentChoice.Off);
                Assert.That(
                    FindOne().Mouths.Select(mouth => mouth.ChoiceOf(EquipmentKind.Crosswalk)),
                    Is.EqualTo(Enumerable.Range(0, count)
                        .Select(j => j <= i ? EquipmentChoice.Off : EquipmentChoice.Auto)));
            }

            Choose(FindOne().Mouths, EquipmentKind.Crosswalk, EquipmentChoice.Auto);
            Assert.That(Network.JunctionEdits, Is.Empty);
        }

        [Test]
        public void EditsOfTwoPlaces_ThatBecameOne_CanBeChangedAndCleared()
        {
            int road = Add(City, (-200, 0, 0), (200, 0, 0));
            AddThrough(City, 0);
            (double x, _, double z) = At(45, 100);
            int moved = Add(City, (60 - x, 0, -z), (60 + x, 0, z));
            foreach (Junction junction in FindAll())
            {
                Choose(junction.Mouths, EquipmentKind.Crosswalk, EquipmentChoice.Off);
            }

            Assert.That(Editor.MovePoints(
                new[] { RoadPointId.Node(Start(moved).Id), RoadPointId.Node(End(moved).Id) },
                new Vec3(-59.8, 0, 0)).Success);
            Assert.That(FindOne().Mouths, Has.Count.EqualTo(6));
            foreach (EquipmentChoice choice in new[] { EquipmentChoice.On, EquipmentChoice.Auto })
            {
                Choose(FindOne().Mouths, EquipmentKind.Crosswalk, choice);
                Assert.That(
                    FindOne().Mouths.Select(mouth => mouth.ChoiceOf(EquipmentKind.Crosswalk)), Is.All.EqualTo(choice));
            }

            Assert.That(Network.JunctionEdits, Is.Empty);
            Assert.That(Network.Roads.Select(item => item.Id), Does.Contain(road));
        }

        [Test]
        public void WhatDidNotFit_IsStillWanted()
        {
            AddThrough(City, 90);
            Add(City, (0, 0, -11), (0, 0, 100));
            JunctionMouth mouth = FindOne().Mouths.Single(item => item.RoadId == Network.Roads[1].Id && !item.LeavesForward);

            Assert.That(mouth.Wanted.HasCrosswalk);
            Assert.That(mouth.Layout.Equipment.HasCrosswalk, Is.False);
        }

        [Test]
        public void NearestCrosswalk_StopsBeforeTheJunction()
        {
            int road = AddThrough(City, 90);
            AddThrough(City, 0);
            Assert.That(Editor.AddCrosswalk(road, 40).Success);
            int id = Network.Crosswalks.Single().Id;
            RoadGap gap = FindOne().Gaps.Single(item => item.RoadId == road).Gap;

            Assert.That(Nearest(60), Is.EqualTo(60));
            double before = Nearest(gap.Start - 1).Value;
            Assert.That(before, Is.LessThan(gap.Start - 5).And.GreaterThan(gap.Start - 9));
            Assert.That(Editor.MoveCrosswalk(id, before).Success);
            Assert.That(Editor.MoveCrosswalk(id, before + 0.01).Error, Is.EqualTo(EditError.NoRoom));
            Assert.That(Nearest(gap.End + 1), Is.GreaterThan(gap.End + 5), "近いほうの側");
            Assert.That(Nearest(-10), Is.GreaterThan(4).And.LessThan(9));
            Assert.That(Nearest(double.NaN), Is.Null);

            Assert.That(RoadEditing.CanAddCrosswalk(FindIndex(), road, 60));
            Assert.That(RoadEditing.CanAddCrosswalk(FindIndex(), road, before), Is.False, "今の横断歩道の上");
            Assert.That(RoadEditing.CanAddCrosswalk(FindIndex(), road, before, true));
            Assert.That(RoadEditing.CanAddCrosswalk(FindIndex(), road, gap.Start - 1, true), Is.False);
            Assert.That(RoadEditing.CanAddCrosswalk(FindIndex(), 999, 60), Is.False);

            double? Nearest(double distance) => RoadEditing.NearestCrosswalk(FindIndex(), road, distance, id);
        }

        [Test]
        public void NearestCrosswalk_OnAShortRoad_IsNowhere()
        {
            int road = Add(City, (0, 0, 0), (12, 0, 0));
            Assert.That(RoadEditing.NearestCrosswalk(FindIndex(), road, 6, 0), Is.Null);
        }

        private void AddCrowded(string shape)
        {
            switch (shape)
            {
                case "3本":
                    AddThrough(City, 0);
                    AddThrough(City, 60);
                    AddThrough(City, 120);
                    break;
                case "枝道と通り抜け":
                    AddThrough(City, 90);
                    AddFrom(City, 0);
                    AddThrough(City, 45);
                    break;
                default:
                    AddThrough(City, 90);
                    Add(City, (0, 0, 0), (0, 0, 100));
                    Add(City, (0.3, 0, 0), (0.3, 0, -100));
                    break;
            }
        }

        private RoadIndex FindIndex() => new RoadIndex(Network, Types);

        private void Choose(
            IEnumerable<JunctionMouth> mouths, EquipmentKind kind, EquipmentChoice choice) =>
            Assert.That(RoadEditing.SetEquipment(Editor, mouths, kind, choice).Success);
    }
}
