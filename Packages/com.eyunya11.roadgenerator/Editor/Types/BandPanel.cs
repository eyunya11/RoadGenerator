using System;
using System.Collections.Generic;
using System.Linq;
using RoadGenerator.Core;
using UnityEngine.UIElements;

namespace RoadGenerator.UnityEditorTools
{
    /// <summary>種類を作る画面の、図で選んだ帯を直す欄。</summary>
    public sealed class BandPanel : VisualElement
    {
        private const double SmallestWidth = 0.1;
        private const double LargestWidth = 30;

        private readonly Label _title = new Label { name = "Selected", style = { marginTop = 6 } };
        private readonly PopupField<BandKind> _kind = Choices<BandKind>("Kind", "帯の種類", RoadTypeText.Band);
        private readonly DoubleField _width = new DoubleField("幅（m）") { name = "Width", isDelayed = true };
        private readonly PopupField<LaneDirection> _direction =
            Choices<LaneDirection>("Direction", "進む向き", RoadTypeText.Direction);
        private readonly PopupField<LineStyle> _line = Choices<LineStyle>("Line", "右の線", RoadTypeText.Line);
        private readonly PopupField<LineColor> _lineColor =
            Choices<LineColor>("LineColor", "右の線の色", RoadTypeText.Color);
        private readonly Button _moveLeft;
        private readonly Button _moveRight;
        private readonly Button _remove;
        private RoadSection _section;
        private int _index;

        /// <param name="change">断面を直す処理。元に戻すときの名前、直し方、直したあとに選ぶ帯の番号を渡す。</param>
        public BandPanel(Action<string, Func<RoadSection, bool>, int> change)
        {
            _moveLeft = new Button(() => Move(-1)) { name = "MoveLeft", text = "← 左へ" };
            _moveRight = new Button(() => Move(1)) { name = "MoveRight", text = "右へ →" };
            _remove = new Button(() =>
            {
                int index = _index;
                change(
                    "帯を消す", section => SectionEditing.Remove(section, index),
                    Math.Min(index, _section.Bands.Count - 2));
            }) { name = "RemoveBand", text = "帯を消す" };

            var buttons = new VisualElement { style = { flexDirection = FlexDirection.Row, flexWrap = Wrap.Wrap } };
            buttons.Add(_moveLeft);
            buttons.Add(_moveRight);
            buttons.Add(new Button(() => Insert(0)) { name = "AddLeft", text = "左に足す" });
            buttons.Add(new Button(() => Insert(1)) { name = "AddRight", text = "右に足す" });
            buttons.Add(_remove);

            // 欄の数は帯の種類で変わる。ボタンを下に置くと、帯を選び直すたびに場所がずれ、押し間違える。
            foreach (VisualElement element in
                new VisualElement[] { _title, buttons, _kind, _width, _direction, _line, _lineColor })
            {
                Add(element);
            }

            _kind.RegisterValueChangedCallback(input =>
            {
                int index = _index;
                change("帯の種類を変える", section => SectionEditing.SetKind(section, index, input.newValue), index);
            });
            _width.RegisterValueChangedCallback(input => SetBand("帯の幅を変える", band =>
                band.Width = RoadTypeWindow.Limit(input.newValue, SmallestWidth, LargestWidth, band.Width)));
            _direction.RegisterValueChangedCallback(input =>
                SetBand("車線の向きを変える", band => band.Direction = input.newValue));
            _line.RegisterValueChangedCallback(input =>
                SetBand("線を変える", band => band.RightLine = input.newValue));
            _lineColor.RegisterValueChangedCallback(input =>
                SetBand("線の色を変える", band => band.RightLineColor = input.newValue));

            void SetBand(string undoName, Action<SectionBand> edit)
            {
                int index = _index;
                change(undoName, section =>
                {
                    edit(section.Bands[index]);
                    return true;
                }, index);
            }

            void Move(int step)
            {
                int index = _index;
                change("帯を動かす", section => SectionEditing.Move(section, index, index + step), index + step);
            }

            // 足した帯は元の帯と同じなので、左に足すときは、2つのうち左を選べばよい。
            void Insert(int step)
            {
                int index = _index;
                change("帯を足す", section => SectionEditing.Insert(section, index), index + step);
            }
        }

        /// <param name="index">帯の番号。帯がなければ、欄を隠す。</param>
        public void Show(RoadSection section, int index)
        {
            _section = section;
            _index = index;
            bool hasBand = index >= 0 && index < section.Bands.Count;
            RoadTypeWindow.SetShown(this, hasBand);
            if (!hasBand)
            {
                return;
            }

            SectionBand band = section.Bands[index];
            bool isLastLane = SectionEditing.IsLastLane(section, index);
            bool hasLine = section.HasLineAfter(index);
            _title.text = $"左から{index + 1}番目の帯（図をクリックして選ぶ）";
            _kind.SetValueWithoutNotify(band.Kind);
            _kind.SetEnabled(!isLastLane);
            _width.SetValueWithoutNotify(band.Width);
            _direction.SetValueWithoutNotify(band.Direction);
            _line.SetValueWithoutNotify(band.RightLine);
            _lineColor.SetValueWithoutNotify(band.RightLineColor);
            RoadTypeWindow.SetShown(_direction, band.Kind == BandKind.Lane);
            RoadTypeWindow.SetShown(_line, hasLine);
            RoadTypeWindow.SetShown(_lineColor, hasLine && band.RightLine != LineStyle.None);
            _moveLeft.SetEnabled(index > 0);
            _moveRight.SetEnabled(index < section.Bands.Count - 1);
            _remove.SetEnabled(!isLastLane);
        }

        internal static PopupField<T> Choices<T>(string name, string label, Func<T, string> nameOf)
        {
            List<T> values = Enum.GetValues(typeof(T)).Cast<T>().ToList();
            return new PopupField<T>(label, values, 0, nameOf, nameOf) { name = name };
        }
    }
}
