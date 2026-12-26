using System;
using System.Collections.Generic;
using System.Linq;
using RoadGenerator.Core;
using UnityEngine.UIElements;

namespace RoadGenerator.UnityEditorTools
{
    /// <summary>選んだ交差点の、種類と、口ごとの設備を変える欄。交差点を選んでいる間に見える。</summary>
    public static class JunctionPanel
    {
        private const long RefreshInterval = 200;
        private const float NoteHeight = 15;
        private const string UndoName = "交差点の設備を変える";

        /// <param name="findTool">今使っている道具を返す。なければ null。</param>
        public static VisualElement Create(Func<RoadDrawingTool> findTool)
        {
            Junction shown = null;
            SignalPanel signal = null;
            var root = new VisualElement { style = { marginBottom = 6, width = 260 } };
            root.Add(new Label("交差点の設備"));

            PopupField<JunctionControl> control = BandPanel.Choices<JunctionControl>("Control", "種類", NameOfControl);
            AddRow(control);
            var mouth = new PopupField<int>("口", new List<int> { 0 }, 0, NameOfMouth, NameOfMouth) { name = "Mouth" };
            root.Add(mouth);

            var reset = new Button { name = "Reset", text = "すべて自動に戻す" };
            var items = new List<(EquipmentKind Kind, PopupField<EquipmentChoice> Field, Label Note)>();
            foreach (EquipmentKind kind in (EquipmentKind[])Enum.GetValues(typeof(EquipmentKind)))
            {
                PopupField<EquipmentChoice> field = BandPanel.Choices<EquipmentChoice>(
                    kind.ToString(), EquipmentText.Kind(kind), choice => NameOfChoice(kind, choice));
                field.RegisterValueChangedCallback(input => Commit(
                    (editor, junction) => RoadEditing.SetEquipment(editor, MouthsOf(junction), kind, input.newValue)));
                items.Add((kind, field, AddRow(field)));
            }

            signal = new SignalPanel((target, edit) =>
            {
                // 入力の途中で、ほかの交差点が選ばれていたら、そちらは変えない。
                if (FindJunction(Tool())?.PlaceIds.Intersect(target.PlaceIds).Any() == true)
                {
                    Commit(edit);
                }
            });
            root.Add(signal);
            root.Add(reset);
            reset.clicked += () => Commit((editor, junction) => editor.ClearJunctionEdits(junction.PlaceIds));
            control.RegisterValueChangedCallback(input => Commit(
                (editor, junction) => RoadEditing.SetControl(editor, junction, input.newValue)));
            mouth.RegisterValueChangedCallback(input => SelectMouth(input.newValue));

            Show();
            root.schedule.Execute(Show).Every(RefreshInterval);
            return root;

            // 理由の行は、空でも場所を取っておく。出たり消えたりすると、下の段が動いてしまう。
            Label AddRow(VisualElement field)
            {
                var note = new Label
                {
                    name = field.name + "Note",
                    style = { height = NoteHeight, fontSize = 11, marginLeft = 4, whiteSpace = WhiteSpace.NoWrap },
                };
                root.Add(field);
                root.Add(note);
                return note;
            }

            RoadDrawingTool Tool()
            {
                RoadDrawingTool tool = findTool();
                return tool != null && tool.Component != null && tool.Component.CanEdit ? tool : null;
            }

            Junction FindJunction(RoadDrawingTool tool) => tool?.SelectedJunction.Find(tool.Component.Index);

            // 選んだ口。すべての口を選んでいれば、すべて。
            IReadOnlyList<JunctionMouth> MouthsOf(Junction junction)
            {
                int number = Tool()?.SelectedJunction.MouthOf(junction) ?? 0;
                return number == 0 ? junction.Mouths : new[] { junction.Mouths[number - 1] };
            }

            void SelectMouth(int number)
            {
                RoadDrawingTool tool = Tool();
                Junction junction = FindJunction(tool);
                if (junction != null)
                {
                    tool.SelectedJunction.SelectMouth(junction, number);
                    tool.Refresh();
                }

                Show();
            }

            void Commit(Func<RoadNetworkEditor, Junction, EditResult> edit)
            {
                RoadDrawingTool tool = Tool();
                Junction junction = FindJunction(tool);
                if (junction != null)
                {
                    tool.Commit(UndoName, editor => edit(editor, junction));
                    tool.Refresh();
                }

                Show();
            }

            void Show()
            {
                RoadDrawingTool tool = Tool();
                tool?.PruneSelection();
                shown = FindJunction(tool);
                RoadTypeWindow.SetShown(root, shown != null);
                if (shown == null)
                {
                    return;
                }

                control.SetValueWithoutNotify(shown.ChosenControl);
                mouth.choices = Enumerable.Range(0, shown.Mouths.Count + 1).ToList();
                mouth.SetValueWithoutNotify(tool.SelectedJunction.MouthOf(shown));

                IReadOnlyList<JunctionMouth> mouths = MouthsOf(shown);
                foreach ((EquipmentKind kind, PopupField<EquipmentChoice> field, Label note) in items)
                {
                    EquipmentChoice[] choices = mouths.Select(item => item.ChoiceOf(kind)).Distinct().ToArray();
                    field.SetValueWithoutNotify(choices[0]);
                    field.showMixedValue = choices.Length > 1;
                    string obstacle = ObstacleTo(kind, mouths);
                    field.SetEnabled(obstacle == "");
                    note.text = obstacle != "" ? obstacle
                        : mouths.Any(item => item.Wanted.Has(kind) && !item.Layout.Equipment.Has(kind))
                            ? "道路が短く、入りません"
                        : kind == EquipmentKind.StopSign && mouths.Any(
                            item => item.Layout.Equipment.HasStopSign && item.Layout.TextStart == null)
                            ? "場所が足りず、文字は入りません" : "";
                }

                signal.Show(tool.Component.Index, shown, tool.Component.SignalAges);
                reset.SetEnabled(tool.Component.Network.JunctionEdits.Any(
                    edit => edit.PlaceIds.Any(shown.PlaceIds.Contains)));
            }

            // 選べない理由。選べるなら空。
            string ObstacleTo(EquipmentKind kind, IReadOnlyList<JunctionMouth> mouths) =>
                kind == EquipmentKind.StopSign && shown.Control != JunctionControl.Stop
                    ? "種類を「止まれ」にすると使えます"
                    : kind != EquipmentKind.Crosswalk && mouths.All(item => item.Layout.EntryLanes.Count == 0)
                        ? "この口から入る車線がありません" : "";

            string NameOfControl(JunctionControl value) => value != JunctionControl.Auto || shown == null
                ? EquipmentText.Control(value)
                : $"{EquipmentText.Control(value)}（{EquipmentText.Control(shown.AutomaticControl)}）";

            string NameOfChoice(EquipmentKind kind, EquipmentChoice value)
            {
                string name = EquipmentText.Choice(value);
                if (value != EquipmentChoice.Auto || shown == null)
                {
                    return name;
                }

                bool[] results = MouthsOf(shown).Select(item => item.Automatic.Has(kind)).Distinct().ToArray();
                return $"{name}（{(results.Length > 1 ? "口による" : results[0] ? "あり" : "なし")}）";
            }
        }

        private static string NameOfMouth(int number) => number == 0 ? "すべての口" : $"{number}";
    }
}
