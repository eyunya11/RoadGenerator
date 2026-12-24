using System;
using System.Collections.Generic;
using RoadGenerator.Core;
using UnityEngine.UIElements;

namespace RoadGenerator.UnityEditorTools
{
    /// <summary>種類を作る画面の、街路樹や街灯の並べ方を決める行。</summary>
    public sealed class ObjectPanel : VisualElement
    {
        private const double LargestDistance = 10;
        private const double LargestSpacing = 200;

        private readonly Toggle _isOn;
        private readonly PopupField<RoadSide> _side;
        private readonly DoubleField _edgeDistance;
        private readonly DoubleField _spacing;

        /// <param name="change">並べ方を直す処理。元に戻すときの名前と、直し方を渡す。</param>
        public ObjectPanel(RoadObjectKind kind, Action<string, Func<RoadObjectRow, bool>> change)
        {
            string title = RangeText.Object(kind);
            name = $"{kind}";
            style.flexDirection = FlexDirection.Row;
            _isOn = new Toggle { name = "IsOn", text = title, style = { width = 66 } };
            _side = new PopupField<RoadSide>(
                "左右", new List<RoadSide> { RoadSide.Both, RoadSide.Left, RoadSide.Right }, 0,
                RangeText.Side, RangeText.Side)
            { name = "Side" };
            _edgeDistance = new DoubleField("端から（m）")
            {
                name = "EdgeDistance", isDelayed = true, tooltip = "歩道の車道側の端から測ります。歩道がなければ、道路の外側の端から測ります。",
            };
            _spacing = new DoubleField("間隔（m）") { name = "Spacing", isDelayed = true };
            Add(_isOn);
            AddField(_side, _side.labelElement);
            AddField(_edgeDistance, _edgeDistance.labelElement);
            AddField(_spacing, _spacing.labelElement);

            _isOn.RegisterValueChangedCallback(input => Set(
                input.newValue ? "を置く" : "をなくす", row => row.IsOn = input.newValue));
            _side.RegisterValueChangedCallback(input => Set("の左右を変える", row => row.Side = input.newValue));
            _edgeDistance.RegisterValueChangedCallback(input => Set("の位置を変える", row =>
                row.EdgeDistance = RoadTypeWindow.Limit(input.newValue, 0, LargestDistance, row.EdgeDistance)));
            _spacing.RegisterValueChangedCallback(input => Set("の間隔を変える", row =>
                row.Spacing = RoadTypeWindow.Limit(
                    input.newValue, RoadObjectRow.ShortestSpacing, LargestSpacing, row.Spacing)));

            void Set(string action, Action<RoadObjectRow> edit) => change(title + action, row =>
            {
                edit(row);
                return true;
            });

            void AddField(VisualElement field, VisualElement label)
            {
                // 1行に収めるために、見出しを文字の幅まで縮める。
                label.style.minWidth = 0;
                label.style.width = StyleKeyword.Auto;
                field.style.flexGrow = 1;
                field.style.flexShrink = 1;
                field.style.flexBasis = 0;
                Add(field);
            }
        }

        public void Show(RoadObjectRow row)
        {
            _isOn.SetValueWithoutNotify(row.IsOn);
            _side.SetValueWithoutNotify(row.Side);
            _edgeDistance.SetValueWithoutNotify(row.EdgeDistance);
            _spacing.SetValueWithoutNotify(row.Spacing);
        }
    }
}
