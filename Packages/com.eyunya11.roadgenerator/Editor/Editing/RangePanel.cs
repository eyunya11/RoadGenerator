using System;
using System.Collections.Generic;
using System.Linq;
using RoadGenerator.Core;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace RoadGenerator.UnityEditorTools
{
    /// <summary>場所ごとの変更を、一覧と数字で直す欄。道路を1本だけ選んでいる間に見える。</summary>
    public static class RangePanel
    {
        private const long RefreshInterval = 200;
        private const float ListHeight = 110;
        private static readonly Color SelectedColor = new Color(1, 0.6f, 0.1f, 0.35f);

        /// <param name="findTool">今使っている道具を返す。なければ null。</param>
        public static VisualElement Create(Func<RoadDrawingTool> findTool)
        {
            string shownRows = null;
            var root = new VisualElement { style = { marginBottom = 6, width = 260 } };
            var header = new VisualElement { style = { flexDirection = FlexDirection.Row } };
            header.Add(new Label("場所ごとの変更") { style = { flexGrow = 1 } });
            header.Add(new Button(OpenMenu) { name = "Add", text = "足す ▼" });
            var rows = new ScrollView { style = { maxHeight = ListHeight } };

            var edit = new VisualElement { name = "Edit" };
            var side = new PopupField<RoadSide>(
                "左右", new List<RoadSide> { RoadSide.Left, RoadSide.Right, RoadSide.Both }, 0, RangeText.Side, RangeText.Side)
            { name = "Side" };
            var start = new DoubleField("始まり（m）") { name = "Start", isDelayed = true, formatString = "0.##" };
            var end = new DoubleField("終わり（m）") { name = "End", isDelayed = true, formatString = "0.##" };
            PopupField<LineStyle> style = BandPanel.Choices<LineStyle>("Style", "線", RoadTypeText.Line);
            PopupField<LineColor> color = BandPanel.Choices<LineColor>("Color", "線の色", RoadTypeText.Color);
            var form = new PopupField<RoadForm>(
                "形", new List<RoadForm> { RoadForm.Ground, RoadForm.Bridge, RoadForm.Tunnel }, 0,
                RangeText.Form, RangeText.Form)
            { name = "Form" };
            var isOn = new PopupField<bool>("置くか", new List<bool> { true, false }, 0, NameOfOn, NameOfOn) { name = "IsOn" };
            foreach (VisualElement field in new VisualElement[] { side, start, end, style, color, form, isOn })
            {
                edit.Add(field);
            }

            root.Add(header);
            root.Add(rows);
            root.Add(edit);

            side.RegisterValueChangedCallback(input => Change(range => range.Side = input.newValue));
            style.RegisterValueChangedCallback(input => Change(range => range.Style = input.newValue));
            color.RegisterValueChangedCallback(input => Change(range => range.Color = input.newValue));
            form.RegisterValueChangedCallback(input => Change(range => range.Form = input.newValue));
            isOn.RegisterValueChangedCallback(input => Change(range => range.IsOn = input.newValue, input.newValue));
            start.RegisterValueChangedCallback(input => MoveEnd(true, input.newValue));
            end.RegisterValueChangedCallback(input => MoveEnd(false, input.newValue));

            Show();
            root.schedule.Execute(Show).Every(RefreshInterval);
            return root;

            RoadDrawingTool Tool()
            {
                RoadDrawingTool tool = findTool();
                return tool != null && tool.Component != null && tool.Component.CanEdit ? tool : null;
            }

            // 選んだ1本の道路。1本だけを選んでいなければ null。
            Road FindRoad(RoadDrawingTool tool) =>
                tool != null && tool.Selection.RoadIds.Count == 1 && tool.Selection.Points.Count == 0
                    ? tool.Component.Network.FindRoad(tool.Selection.RoadIds.First()) : null;

            void OpenMenu()
            {
                RoadDrawingTool tool = Tool();
                Road road = FindRoad(tool);
                RoadShape shape = road == null ? null : tool.Component.Index.Shape(road.Id);
                if (shape != null)
                {
                    RoadMenu.Present(RoadMenu.RangeItems(tool, road.Id, shape.Length / 2, RoadSide.Both, "").ToArray());
                }
            }

            void Select(int index)
            {
                RoadDrawingTool tool = Tool();
                Road road = FindRoad(tool);
                if (road != null)
                {
                    tool.Tidier.Cancel();
                    tool.Selection.SelectRange(tool.Component.Network, road.Id, index);
                    tool.Refresh();
                }

                Show();
            }

            void Remove(int index)
            {
                RoadDrawingTool tool = Tool();
                Road road = FindRoad(tool);
                if (road != null)
                {
                    tool.Commit("場所ごとの変更を消す", editor => editor.RemoveRange(road.Id, index));
                    tool.Refresh();
                }

                Show();
            }

            void MoveEnd(bool isStart, double value)
            {
                RoadDrawingTool tool = Tool();
                Road road = FindRoad(tool);
                int index = tool?.Selection.RangeIndex ?? -1;
                RoadShape shape = road == null ? null : tool.Component.Index.Shape(road.Id);
                if (shape == null || index < 0 || double.IsNaN(value) || double.IsInfinity(value))
                {
                    Show();
                    return;
                }

                double to = RangeEditing.MoveTo(shape, road, index, isStart, value, 0, true);
                Change(range =>
                {
                    if (isStart)
                    {
                        range.Start = to;
                    }
                    else
                    {
                        range.End = to;
                    }
                });
            }

            void Change(Action<RoadRange> change, bool usesObjects = false)
            {
                RoadDrawingTool tool = Tool();
                Road road = FindRoad(tool);
                int index = tool?.Selection.RangeIndex ?? -1;
                if (road != null && index >= 0)
                {
                    RoadRange range = road.Ranges[index].Clone();
                    change(range);
                    tool.Commit(
                        "場所ごとの変更を直す", editor => editor.ChangeRange(road.Id, index, range),
                        usesObjects: usesObjects);
                    tool.Refresh();
                }

                Show();
            }

            void Show()
            {
                RoadDrawingTool tool = Tool();
                if (tool != null)
                {
                    tool.Selection.Prune(tool.Component.Network);
                }

                Road road = FindRoad(tool);
                RoadTypeWindow.SetShown(root, road != null);
                if (road == null)
                {
                    return;
                }

                int selected = tool.Selection.RangeIndex;
                ShowRows(road, selected);
                RoadTypeWindow.SetShown(edit, selected >= 0);
                if (selected < 0)
                {
                    return;
                }

                RoadRange range = road.Ranges[selected];
                bool isLine = range.Kind == RangeKind.CenterLine || range.Kind == RangeKind.LaneLine
                    || range.Kind == RangeKind.OuterLine;
                side.SetValueWithoutNotify(range.Side);

                // 値が同じなら、打っている途中の文字は書き直されない。
                start.SetValueWithoutNotify(range.Start);
                end.SetValueWithoutNotify(range.End);
                style.SetValueWithoutNotify(range.Style);
                color.SetValueWithoutNotify(range.Color);
                form.SetValueWithoutNotify(range.Form);
                isOn.SetValueWithoutNotify(range.IsOn);
                RoadTypeWindow.SetShown(side, RangeEditing.HasSide(range.Kind));
                RoadTypeWindow.SetShown(style, isLine);
                RoadTypeWindow.SetShown(color, isLine && range.Style != LineStyle.None);
                RoadTypeWindow.SetShown(form, range.Kind == RangeKind.Form);
                RoadTypeWindow.SetShown(isOn, range.Kind == RangeKind.Objects);
            }

            void ShowRows(Road road, int selected)
            {
                (int Index, string Text)[] items = road.Ranges
                    .Select((range, index) => (Index: index, Range: range)).OrderBy(item => item.Range.Start)
                    .Select(item => (item.Index, RangeText.Row(item.Range))).ToArray();

                // 作り直すと、押している途中のボタンが消えてクリックにならない。変わったときだけ作り直す。
                string text = $"{road.Id} {selected} {string.Join("\n", items)}";
                if (text == shownRows)
                {
                    return;
                }

                shownRows = text;
                rows.Clear();
                foreach ((int index, string name) in items)
                {
                    var row = new VisualElement { style = { flexDirection = FlexDirection.Row } };
                    var select = new Button(() => Select(index)) { name = "Select", text = name };
                    select.style.flexGrow = 1;
                    select.style.flexShrink = 1;
                    select.style.unityTextAlign = TextAnchor.MiddleLeft;
                    select.style.overflow = Overflow.Hidden;
                    if (index == selected)
                    {
                        select.style.backgroundColor = SelectedColor;
                    }

                    row.Add(select);
                    row.Add(new Button(() => Remove(index)) { name = "Remove", text = "消す" });
                    rows.Add(row);
                }
            }
        }

        private static string NameOfOn(bool isOn) => isOn ? "あり" : "なし";
    }
}
