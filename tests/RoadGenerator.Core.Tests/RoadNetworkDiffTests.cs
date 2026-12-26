using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;

namespace RoadGenerator.Core.Tests
{
    public class RoadNetworkDiffTests
    {
        private const string City = "city-two-lane";
        private const string Rural = "rural-two-lane";

        private RoadNetwork _before;
        private RoadNetwork _after;
        private RoadNetworkEditor _editor;
        private int _first;
        private int _second;

        /// <summary>種類が違い、端の点を共有する2本と、離れた1本。</summary>
        [SetUp]
        public void SetUp()
        {
            _before = new RoadNetwork();
            var editor = new RoadNetworkEditor(_before, new RoadTypeLibrary(StandardRoadTypes.All));
            _first = editor.AddRoad(City, Points((0, 0), (50, 0), (50, 50))).RoadId;
            _second = editor.AddRoad(Rural, Points((50, 50), (90, 50))).RoadId;
            editor.AddRoad(City, Points((0, 200), (50, 200)));
            _before.FindRoad(_first).Ranges.Add(new RoadRange { Start = 10, End = 20 });
            _before.FindRoad(_first).Heights.Add(new RoadHeight { Distance = 10, Height = 1 });
            _before.Crossings.Add(new RoadCrossing { Id = 90, FirstRoadId = _first, SecondRoadId = _second });
            _after = _before.Clone();
            _editor = new RoadNetworkEditor(_after, new RoadTypeLibrary(StandardRoadTypes.All));
        }

        [Test]
        public void Copy_HasNoChanges() => AssertChanged();

        [Test]
        public void AddedRoad_IsFound()
        {
            int added = _editor.AddRoad(City, Points((0, 300), (50, 300))).RoadId;
            AssertChanged(added);
        }

        [Test]
        public void RemovedRoad_IsFound()
        {
            _editor.RemoveRoad(_first);
            AssertChanged(_first, _second); // 交わる相手も変わる
        }

        [Test]
        public void SharedNode_ChangesBothRoads()
        {
            _after.FindNode(_after.FindRoad(_first).EndNodeId).Position = new Vec3(50, 1, 50);
            AssertChanged(_first, _second);
        }

        [Test]
        public void MissingNode_ChangesTheRoad()
        {
            _after.Nodes.Remove(_after.FindNode(_after.FindRoad(_first).StartNodeId));
            AssertChanged(_first);
        }

        [Test]
        public void RepeatedNumber_UsesTheFirstRoad()
        {
            _after.Roads.Add(new Road { Id = _first, TypeId = Rural });
            AssertChanged();
        }

        [TestCaseSource(nameof(Fields))]
        public void EveryField_IsCompared(Type owner, FieldInfo field)
        {
            Road road = _after.FindRoad(_first);
            object target = owner == typeof(Road) ? road
                : owner == typeof(RoadCorner) ? (object)road.Corners[0]
                : owner == typeof(RoadHeight) ? (object)road.Heights[0] : road.Ranges[0];
            field.SetValue(target, Changed(field.GetValue(target)));

            Assert.That(RoadNetworkDiff.ChangedRoadIds(_before, _after), Does.Contain(_first));
        }

        [TestCaseSource(nameof(CrossingFields))]
        public void EveryCrossingField_ChangesBothRoads(FieldInfo field)
        {
            RoadCrossing crossing = _after.Crossings[0];
            field.SetValue(crossing, Changed(field.GetValue(crossing)));

            Assert.That(RoadNetworkDiff.ChangedRoadIds(_before, _after), Is.SupersetOf(new[] { _first, _second }));
        }

        [Test]
        public void Crosswalks_ChangeTheirRoad()
        {
            _after.Crosswalks.Add(new RoadCrosswalk { Id = 91, RoadId = _first, Distance = 20 });
            AssertChanged(_first);
            _before.Crosswalks.Add(new RoadCrosswalk { Id = 91, RoadId = _first, Distance = 20 });
            AssertChanged();
            _after.Crosswalks[0].Distance = 21;
            AssertChanged(_first);
        }

        [Test]
        public void JunctionEdits_ChangeEveryRoadOfThePlace()
        {
            _before.JunctionEdits.Add(new JunctionEdit { PlaceIds = { 90 }, Mouths = { new MouthEdit { RoadId = _first } } });
            AssertChanged(_first, _second);
            _after.JunctionEdits.Add(_before.JunctionEdits[0].Clone());
            AssertChanged();
            _after.JunctionEdits[0].Control = JunctionControl.Stop;
            AssertChanged(_first, _second);
            _after.JunctionEdits[0].Control = JunctionControl.Auto;
            _after.JunctionEdits[0].Mouths[0].StopLine = EquipmentChoice.Off;
            AssertChanged(_first, _second);
        }

        [Test]
        public void AddedAndRemovedCrossings_ChangeBothRoads()
        {
            _after.Crossings.Clear();
            AssertChanged(_first, _second);
            Assert.That(RoadNetworkDiff.ChangedRoadIds(_after, _before), Is.EqualTo(new[] { _first, _second }));
        }

        private static IEnumerable<TestCaseData> CrossingFields() =>
            from field in typeof(RoadCrossing).GetFields(BindingFlags.Public | BindingFlags.Instance)
            where field.Name != nameof(RoadCrossing.Id)
            select new TestCaseData(field).SetName($"EveryCrossingField_ChangesBothRoads({field.Name})");

        private static IEnumerable<TestCaseData> Fields() =>
            from owner in new[] { typeof(Road), typeof(RoadCorner), typeof(RoadRange), typeof(RoadHeight) }
            from field in owner.GetFields(BindingFlags.Public | BindingFlags.Instance)
            where field.Name != nameof(Road.Id)
            select new TestCaseData(owner, field).SetName($"EveryField_IsCompared({owner.Name}.{field.Name})");

        private static object Changed(object value) => value switch
        {
            int number => number + 1,
            double number => number + 1,
            bool flag => !flag,
            string text => text + "x",
            Vec3 position => new Vec3(position.X + 1, position.Y, position.Z),
            Enum choice => Enum.GetValues(choice.GetType()).Cast<object>().First(other => !other.Equals(choice)),
            List<RoadCorner> _ => new List<RoadCorner>(),
            List<RoadRange> _ => new List<RoadRange>(),
            List<RoadHeight> _ => new List<RoadHeight>(),
            _ => throw new NotSupportedException($"{value} を変える方法を、このテストに足す"),
        };

        private static Vec3[] Points(params (double X, double Z)[] points) =>
            points.Select(p => new Vec3(p.X, 0, p.Z)).ToArray();

        private void AssertChanged(params int[] ids) =>
            Assert.That(RoadNetworkDiff.ChangedRoadIds(_before, _after), Is.EqualTo(ids));
    }
}
