using System;
using System.Linq;
using System.Text.Json;
using NUnit.Framework;

namespace RoadGenerator.Core.Tests
{
    public class SignalDataTests : JunctionFixture
    {
        private int _road;
        private int _other;

        [SetUp]
        public void AddCross()
        {
            _road = AddThrough(City, 90);
            _other = AddThrough(City, 0);
        }

        private int Place => Network.Crossings.Single().Id;

        private SignalEdit Saved => Network.JunctionEdits.Single().Signal;

        [Test]
        public void SetSignal_SavesAndRaisesTheVersion()
        {
            Assert.That(Network.Version, Is.EqualTo(4));
            EditResult result = Editor.SetSignal(Place, new SignalEdit { MainGreen = 50 });

            Assert.That(result.Success, result.Error.ToString());
            Assert.That(Saved.MainGreen, Is.EqualTo(50));
            Assert.That(Network.Version, Is.EqualTo(6));
            Assert.That(FindOne().Signal.MainGreen, Is.EqualTo(50));
        }

        [Test]
        public void OnlyStyleAndAge_ChangeTheRoads()
        {
            RoadNetwork before = Network.Clone();
            Assert.That(RoadNetworkDiff.HasSameJunctionEdits(before, Network));
            Assert.That(Set(new SignalEdit { MainGreen = 50 }), Is.Empty);
            Assert.That(RoadNetworkDiff.HasSameJunctionEdits(before, Network), Is.False);
            Assert.That(Set(new SignalEdit { MainGreen = 50, Night = EquipmentChoice.On, NightStart = 22 }), Is.Empty);
            Assert.That(
                Set(new SignalEdit { MainGreen = 50, Style = SignalStyle.Vertical }),
                Is.EquivalentTo(new[] { _road, _other }));
            before = Network.Clone();
            Assert.That(Set(new SignalEdit { Style = SignalStyle.Vertical }), Is.Empty);
            Assert.That(
                Set(new SignalEdit { Style = SignalStyle.Vertical, Age = SignalAge.Old }),
                Is.EquivalentTo(new[] { _road, _other }));

            int[] Set(SignalEdit signal)
            {
                EditResult result = Editor.SetSignal(Place, signal);
                Assert.That(result.Success, result.Error.ToString());
                Assert.That(
                    RoadNetworkDiff.ChangedRoadIds(before, Network), Is.EquivalentTo(result.ChangedRoadIds), "比べた結果");
                return result.ChangedRoadIds.ToArray();
            }
        }

        [Test]
        public void SetSignal_CopiesTheValue()
        {
            var edit = new SignalEdit { Yellow = 4 };
            Editor.SetSignal(Place, edit);
            edit.Yellow = 9;
            RoadNetwork copy = Network.Clone();
            copy.JunctionEdits[0].Signal.Yellow = 8;

            Assert.That(Saved.Yellow, Is.EqualTo(4));
        }

        [Test]
        public void UntouchedJunction_HasAnEmptySignal()
        {
            Assert.That(FindOne().Signal.IsEmpty);
            Assert.That(new SignalEdit { Style = SignalStyle.Vertical }.IsEmpty, Is.False);
            Assert.That(new SignalEdit { Age = SignalAge.Old }.IsEmpty, Is.False);
            Assert.That(new SignalEdit { Night = EquipmentChoice.Off }.IsEmpty, Is.False);
            Assert.That(new SignalEdit { NightEnd = 4 }.IsEmpty, Is.False);
        }

        [Test]
        public void EmptySignal_IsNotSaved_ButOtherEditsStay()
        {
            Editor.SetSignal(Place, new SignalEdit { MainGreen = 50 });
            Editor.SetSignal(Place, new SignalEdit());
            Assert.That(Network.JunctionEdits, Is.Empty);

            Editor.SetJunctionControl(Place, JunctionControl.Signal);
            Editor.SetSignal(Place, new SignalEdit { MainGreen = 50 });
            Editor.SetSignal(Place, new SignalEdit());
            Assert.That(Network.JunctionEdits.Single().Control, Is.EqualTo(JunctionControl.Signal));
        }

        [Test]
        public void BadValues_AreRefused()
        {
            foreach (double value in new[] { double.NaN, double.PositiveInfinity })
            {
                Refuse(EditError.NotFinite, edit => edit.MainGreen = value);
                Refuse(EditError.NotFinite, edit => edit.NightStart = value);
            }

            foreach (double value in new[] { -1, 600.5 })
            {
                Refuse(EditError.OutOfRange, edit => edit.MainGreen = value);
                Refuse(EditError.OutOfRange, edit => edit.OtherGreen = value);
                Refuse(EditError.OutOfRange, edit => edit.Yellow = value);
                Refuse(EditError.OutOfRange, edit => edit.AllRed = value);
            }

            Refuse(EditError.OutOfRange, edit => edit.NightStart = 24.5);
            Refuse(EditError.OutOfRange, edit => edit.NightEnd = -1);
            Refuse(EditError.OutOfRange, edit => edit.NightStart = edit.NightEnd = 3);
            AssertRefused(EditError.NotFound, () => Editor.SetSignal(999, new SignalEdit()));

            void Refuse(EditError error, Action<SignalEdit> change)
            {
                var edit = new SignalEdit();
                change(edit);
                AssertRefused(error, () => Editor.SetSignal(Place, edit));
            }
        }

        [Test]
        public void BrokenSavedValues_AreReported()
        {
            Editor.SetSignal(Place, new SignalEdit { MainGreen = 50 });
            Assert.That(RoadNetworkValidator.Validate(Network, Types), Is.Empty);
            foreach (double value in new[] { double.NaN, -3 })
            {
                Saved.MainGreen = value;
                Assert.That(
                    RoadNetworkValidator.Validate(Network, Types).Select(problem => problem.Kind),
                    Is.EqualTo(new[] { NetworkProblemKind.InvalidNumber }));
            }
        }

        [Test]
        public void MergedPlaces_KeepTheSignal()
        {
            Editor.SetSignal(Place, new SignalEdit { MainGreen = 50 });
            AddFrom(Residential, 45);

            Assert.That(FindOne().Signal.MainGreen, Is.EqualTo(50));
            Assert.That(RoadEditing.SetSignal(Editor, FindOne(), new SignalEdit()).Success);
            Assert.That(FindOne().Signal.IsEmpty);
        }

        [Test]
        public void MergedPlaces_ChangeTogether()
        {
            // 前の変更が、まとまった交差点の、番号の大きいほうの場所にだけ残っている。
            Add(City, (8, 0, 0), (8, 0, 100));
            Junction merged = FindOne();
            Assert.That(merged.PlaceIds, Has.Count.GreaterThan(1));
            Editor.SetSignal(merged.PlaceIds.Last(), new SignalEdit { Style = SignalStyle.Vertical, MainGreen = 50 });
            Assert.That(FindOne().Signal.Style, Is.EqualTo(SignalStyle.Vertical));

            RoadNetwork before = Network.Clone();
            Assert.That(RoadEditing.SetSignal(Editor, FindOne(), new SignalEdit { MainGreen = 50 }).Success);

            Assert.That(FindOne().Signal.Style, Is.EqualTo(SignalStyle.Horizontal));
            Assert.That(RoadNetworkDiff.ChangedRoadIds(before, Network), Is.Not.Empty, "灯器を作り直す");
            Assert.That(Network.JunctionEdits.Count(edit => !edit.Signal.IsEmpty), Is.EqualTo(1));
        }

        [Test]
        public void SplitAndJoined_KeepsTheSignal()
        {
            Editor.SetSignal(Place, new SignalEdit { MainGreen = 50 });
            Editor.Split(_road, 100);
            Assert.That(FindOne().Signal.MainGreen, Is.EqualTo(50));
            Assert.That(Editor.Join(End(_road).Id).Success);
            Assert.That(FindOne().Signal.MainGreen, Is.EqualTo(50));
        }

        [Test]
        public void ReplacedPlace_KeepsBothKindsOfEdits()
        {
            // 種類は片方、秒数はもう片方だけが持っていても、まとめたあとに両方が残る。
            Editor.SetSignal(Place, new SignalEdit { MainGreen = 50 });
            Editor.SetJunctionControl(Place, JunctionControl.Stop);
            Editor.Split(_road, 100);

            Assert.That(FindOne().Signal.MainGreen, Is.EqualTo(50));
            Assert.That(FindOne().Control, Is.EqualTo(JunctionControl.Stop));
        }

        [Test]
        public void Button_IsSaved_AndSurvivesRoadEdits()
        {
            int id = AddCrosswalk(40);
            Assert.That(Network.Version, Is.EqualTo(5));
            Assert.That(Editor.SetCrosswalkButton(id, true).ChangedRoadIds, Is.EqualTo(new[] { _road }));
            Assert.That(Network.Version, Is.EqualTo(6));

            Editor.Reverse(_road);
            Editor.Split(_road, 60);
            Editor.MoveCrosswalk(id, Network.FindCrosswalk(id).Distance + 1);
            Assert.That(Network.FindCrosswalk(id).HasButton);
            Assert.That(Network.Clone().FindCrosswalk(id).HasButton);

            Editor.SetCrosswalkButton(id, false);
            Assert.That(Network.FindCrosswalk(id).HasButton, Is.False);
            AssertRefused(EditError.NotFound, () => Editor.SetCrosswalkButton(999, true));
        }

        [Test]
        public void Diff_SeesChangesOfTheShape()
        {
            int id = AddCrosswalk(40);
            Editor.SetSignal(Place, new SignalEdit { MainGreen = 50 });
            foreach (Action<SignalEdit> change in new Action<SignalEdit>[]
            {
                edit => edit.Style = SignalStyle.Vertical, edit => edit.Age = SignalAge.Old,
            })
            {
                RoadNetwork changed = Network.Clone();
                change(changed.JunctionEdits[0].Signal);
                Assert.That(RoadNetworkDiff.ChangedRoadIds(Network, changed), Is.EquivalentTo(new[] { _road, _other }));
            }

            RoadNetwork pressed = Network.Clone();
            pressed.FindCrosswalk(id).HasButton = true;
            Assert.That(RoadNetworkDiff.ChangedRoadIds(Network, pressed), Is.EqualTo(new[] { _road }));
            Assert.That(RoadNetworkDiff.ChangedRoadIds(Network, Network.Clone()), Is.Empty);
        }

        [Test]
        public void OldData_IsAllAutomatic()
        {
            RoadNetwork old = JsonSerializer.Deserialize<RoadNetwork>(
                "{\"Version\":5,\"JunctionEdits\":[{\"PlaceIds\":[3],\"Control\":1}],"
                + "\"Crosswalks\":[{\"Id\":9,\"RoadId\":1,\"Distance\":5}]}",
                new JsonSerializerOptions { IncludeFields = true });

            Assert.That(old.JunctionEdits.Single().Signal.IsEmpty);
            Assert.That(old.Crosswalks.Single().HasButton, Is.False);
        }

        private int AddCrosswalk(double distance)
        {
            Assert.That(Editor.AddCrosswalk(_road, distance).Success);
            return Network.Crosswalks.Last().Id;
        }
    }
}
