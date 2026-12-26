using System;
using System.Collections.Generic;
using System.Linq;
using RoadGenerator.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace RoadGenerator.UnityEditorTools
{
    /// <summary>選んだ交差点の、信号の形、秒数、夜の点滅を変える欄。</summary>
    internal sealed class SignalPanel : VisualElement
    {
        private const float NameWidth = 86;
        private const float NoteHeight = 28;

        private readonly Action<Junction, Func<RoadNetworkEditor, Junction, EditResult>> _commit;
        private readonly PopupField<SignalStyle> _style;
        private readonly PopupField<SignalAge> _age;
        private readonly TextField _mainGreen;
        private readonly TextField _otherGreen;
        private readonly TextField _yellow;
        private readonly TextField _allRed;
        private readonly Label _cycle = new Label { name = "Cycle", style = { marginLeft = 4 } };
        private readonly PopupField<EquipmentChoice> _night;
        private readonly TextField _nightStart;
        private readonly TextField _nightEnd;
        private readonly VisualElement _hours;
        private readonly Label _note = new Label
        {
            name = "SignalNote",
            style = { height = NoteHeight, fontSize = 11, marginLeft = 4, whiteSpace = WhiteSpace.Normal },
        };

        // 最後に見せた交差点。
        private Junction _shown;
        private SignalAge _automaticAge;

        // 断った入力の理由。次に正しく入れるまで出す。
        private string _rejection = "";

        /// <param name="commit">見せていた交差点が今も選ばれていれば、Ctrl+Zで戻せる形で編集する。</param>
        public SignalPanel(Action<Junction, Func<RoadNetworkEditor, Junction, EditResult>> commit)
        {
            _commit = commit;
            name = "Signal";
            _style = BandPanel.Choices<SignalStyle>("SignalStyle", "信号機の形", SignalText.Style);
            _age = BandPanel.Choices<SignalAge>("SignalAge", "信号機の新旧", NameOfAge);
            _night = BandPanel.Choices<EquipmentChoice>("Night", "夜の点滅", NameOfNight);
            _style.RegisterValueChangedCallback(input => Change(signal => signal.Style = input.newValue));
            _age.RegisterValueChangedCallback(input => Change(signal => signal.Age = input.newValue));
            _night.RegisterValueChangedCallback(input => Change(signal => signal.Night = input.newValue));
            _mainGreen = Seconds("MainGreen", "主", signal => signal.MainGreen, (signal, value) => signal.MainGreen = value);
            _otherGreen = Seconds(
                "OtherGreen", "ほか", signal => signal.OtherGreen, (signal, value) => signal.OtherGreen = value);
            _yellow = Seconds("Yellow", "黄", signal => signal.Yellow, (signal, value) => signal.Yellow = value);
            _allRed = Seconds("AllRed", "すべて赤", signal => signal.AllRed, (signal, value) => signal.AllRed = value);
            _nightStart = Time(
                "NightStart", "始まり", signal => signal.NightStart, (signal, value) => signal.NightStart = value);
            _nightEnd = Time("NightEnd", "終わり", signal => signal.NightEnd, (signal, value) => signal.NightEnd = value);
            _hours = Row("点滅の時間", _nightStart, _nightEnd);

            Add(_style);
            Add(_age);
            Add(Row("青（秒）", _mainGreen, _otherGreen));
            Add(Row("黄と赤（秒）", _yellow, _allRed));
            Add(_cycle);
            Add(_night);
            Add(_hours);
            Add(_note);
        }

        private IEnumerable<TextField> Inputs =>
            new[] { _mainGreen, _otherGreen, _yellow, _allRed, _nightStart, _nightEnd };

        /// <param name="ages">交差点で決めていないときの、灯器の新旧。</param>
        public void Show(RoadIndex index, Junction junction, SignalAge ages)
        {
            if (_shown == null || !_shown.PlaceIds.Intersect(junction.PlaceIds).Any())
            {
                // 前の交差点の、書きかけの入力を残さない。
                _rejection = "";
                foreach (TextField input in Inputs)
                {
                    input.SetValueWithoutNotify("");
                }
            }

            _shown = junction;
            _automaticAge = JunctionObjects.AutomaticAge(junction, ages);
            SignalEdit signal = junction.Signal;
            _style.SetValueWithoutNotify(signal.Style);
            _age.SetValueWithoutNotify(signal.Age);
            _night.SetValueWithoutNotify(signal.Night);
            SetText(_mainGreen, SignalText.Seconds(signal.MainGreen));
            SetText(_otherGreen, SignalText.Seconds(signal.OtherGreen));
            SetText(_yellow, SignalText.Seconds(signal.Yellow));
            SetText(_allRed, SignalText.Seconds(signal.AllRed));
            SetText(_nightStart, SignalText.Time(signal.NightStart));
            SetText(_nightEnd, SignalText.Time(signal.NightEnd));

            SignalPlan plan = SignalPlan.Create(junction);
            bool isSignal = junction.Control == JunctionControl.Signal;
            foreach (VisualElement row in Children().Where(row => row != _note))
            {
                row.SetEnabled(isSignal);
            }

            if (plan == null)
            {
                _cycle.text = "1周";
                _note.text = isSignal ? "入る車線も横断歩道もないので、色は変わりません" : SignalText.NotSignal;
                return;
            }

            const double secondsInHour = 3600;
            var day = new SignalDay(plan, junction, 0);
            SignalPhase other = plan.Phases.FirstOrDefault(phase => !phase.IsMain && phase.Mouths.Count > 0);
            _otherGreen.SetEnabled(other != null);
            _hours.SetEnabled(isSignal && signal.Night != EquipmentChoice.Off
                && (signal.Night == EquipmentChoice.On || SignalDay.FlashesAutomatically(junction)));
            Hint(_mainGreen, SignalText.Seconds(plan.Phases[0].Green));
            Hint(_otherGreen, SignalText.Seconds(other?.Green ?? 0));
            Hint(_yellow, SignalText.Seconds(plan.Yellow));
            Hint(_allRed, SignalText.Seconds(plan.AllRed));
            Hint(_nightStart, SignalText.Time(day.NightStart / secondsInHour));
            Hint(_nightEnd, SignalText.Time(day.NightEnd / secondsInHour));
            _cycle.text = $"1周 {SignalText.Seconds(plan.Cycle)}秒";
            _note.text = _rejection != "" ? _rejection : NoteFor(index, junction, plan);
        }

        private static string NoteFor(RoadIndex index, Junction junction, SignalPlan plan)
        {
            SignalPhase[] extended = plan.Phases.Where(phase => phase.IsExtended).ToArray();
            if (extended.Length > 0)
            {
                IEnumerable<string> greens = extended
                    .Select(phase => $"{(phase.IsMain ? "主" : "ほか")}の青を{SignalText.Seconds(phase.Green)}秒").Distinct();
                return $"歩行者が渡れるように、{string.Join("、", greens)}に延ばしています";
            }

            double? near = SignalNeighbors.NearestWithin150(index, junction);
            return near == null ? "" : $"隣の信号まで{Math.Floor(near.Value)} mです（150 m以上が目安）";
        }

        // 打っている間も更新されるので、値が変わったときだけ入れる。書きかけの文字は、決まるまで値にならない。
        private static void SetText(TextField field, string text)
        {
            if (field.value != text)
            {
                field.SetValueWithoutNotify(text);
            }
        }

        private static void Hint(TextField field, string text) => field.textEdition.placeholder = text;

        private static VisualElement Row(string title, params TextField[] inputs)
        {
            var row = new VisualElement { style = { flexDirection = FlexDirection.Row } };
            row.Add(new Label(title)
            {
                style = { width = NameWidth, marginLeft = 4, unityTextAlign = TextAnchor.MiddleLeft },
            });
            foreach (TextField input in inputs)
            {
                row.Add(input);
            }

            return row;
        }

        private TextField Seconds(
            string id, string label, Func<SignalEdit, double> read, Action<SignalEdit, double> write) =>
            Input(id, label, SignalText.ReadSeconds, SignalText.Seconds, SignalText.BadSeconds, read, write);

        private TextField Time(
            string id, string label, Func<SignalEdit, double> read, Action<SignalEdit, double> write) =>
            Input(id, label, SignalText.ReadTime, SignalText.Time, SignalText.BadTime, read, write);

        private TextField Input(
            string id, string label, Func<string, double?> parse, Func<double, string> format, string reason,
            Func<SignalEdit, double> read, Action<SignalEdit, double> write)
        {
            var field = new TextField(label) { name = id, isDelayed = true, style = { flexGrow = 1, flexBasis = 0 } };
            field.labelElement.style.minWidth = 0;
            field.labelElement.style.fontSize = 11;
            field.RegisterValueChangedCallback(input =>
            {
                if (_shown == null)
                {
                    return;
                }

                double? value = parse(input.newValue);
                SignalEdit changed = _shown.Signal.Clone();
                write(changed, value ?? 0);
                _rejection = value == null ? reason
                    : changed.NightStart != 0 && changed.NightStart == changed.NightEnd ? SignalText.SameTimes : "";
                field.SetValueWithoutNotify(format(read(_rejection == "" ? changed : _shown.Signal)));
                if (_rejection != "")
                {
                    _note.text = _rejection;
                }
                else
                {
                    Change(signal => write(signal, value.Value));
                }
            });
            return field;
        }

        private void Change(Action<SignalEdit> change)
        {
            _commit(_shown, (editor, junction) =>
            {
                SignalEdit signal = junction.Signal.Clone();
                change(signal);
                return RoadEditing.SetSignal(editor, junction, signal);
            });
        }

        private string NameOfAge(SignalAge age) => age != SignalAge.Auto || _shown == null
            ? SignalText.Age(age) : $"{SignalText.Age(age)}（{SignalText.Age(_automaticAge)}）";

        private string NameOfNight(EquipmentChoice choice) => choice != EquipmentChoice.Auto || _shown == null
            ? EquipmentText.Choice(choice)
            : $"{EquipmentText.Choice(choice)}（{(SignalDay.FlashesAutomatically(_shown) ? "あり" : "なし")}）";
    }
}
