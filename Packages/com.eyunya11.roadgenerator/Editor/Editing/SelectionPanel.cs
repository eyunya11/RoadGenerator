using System;
using System.Collections.Generic;
using System.Linq;
using RoadGenerator.Core;
using UnityEditor;
using UnityEngine.UIElements;

namespace RoadGenerator.UnityEditorTools
{
    /// <summary>選んだ道路と点をまとめて直す欄。選んでいる間だけ見える。</summary>
    public static class SelectionPanel
    {
        private const long RefreshInterval = 200;

        /// <param name="findTool">今使っている道具を返す。なければ null。</param>
        public static VisualElement Create(Func<RoadDrawingTool> findTool)
        {
            var root = new VisualElement { style = { marginBottom = 6 } };
            var summary = new Label();
            var types = new PopupField<string>("種類で絞り込む")
            {
                formatListItemCallback = id => DrawingText.InMenu(NameOf(id)), formatSelectedValueCallback = NameOf,
            };
            var corners = new VisualElement();
            var overlaps = new Button { name = "Overlaps" };
            var radius = new DoubleField("半径（m）") { isDelayed = true };
            corners.Add(radius);
            corners.Add(new Button(() => SetRadius(null)) { text = "半径をいつも最大にする" });
            root.Add(summary);
            root.Add(types);
            root.Add(corners);
            overlaps.clicked += () =>
            {
                RoadDrawingTool tool = Tool();
                if (tool != null)
                {
                    int[] roads = tool.Selection.RoadIds.ToArray();
                    tool.Commit(JunctionMenu.AddOverlaps, editor => editor.AddCrossings(roads));
                    tool.Refresh();
                    Show();
                }
            };
            root.Add(overlaps);

            types.RegisterValueChangedCallback(change =>
            {
                RoadDrawingTool tool = Tool();
                if (tool != null && !string.IsNullOrEmpty(change.newValue))
                {
                    tool.Selection.KeepType(tool.Component.Network, change.newValue);
                    tool.Refresh();
                }

                Show();
            });
            radius.RegisterValueChangedCallback(change =>
            {
                if (change.newValue > 0 && !double.IsInfinity(change.newValue))
                {
                    SetRadius(change.newValue);
                }

                Show();
            });

            Show();
            root.schedule.Execute(Show).Every(RefreshInterval);
            return root;

            RoadDrawingTool Tool()
            {
                RoadDrawingTool tool = findTool();
                return tool != null && tool.Component != null && tool.Component.CanEdit ? tool : null;
            }

            void SetRadius(double? value)
            {
                RoadDrawingTool tool = Tool();
                if (tool != null)
                {
                    RoadPointId[] points = CornersOf(tool);
                    tool.Commit("半径を変える", editor => RoadEditing.SetRadius(editor, points, value));
                    tool.Refresh();
                    Show();
                }
            }

            void Show()
            {
                RoadDrawingTool tool = Tool();
                if (tool != null)
                {
                    tool.Selection.Prune(tool.Component.Network);
                }

                bool isVisible = tool != null && !tool.Selection.IsEmpty;
                root.style.display = Display(isVisible);
                if (!isVisible)
                {
                    return;
                }

                summary.text = $"道路 {tool.Selection.RoadIds.Count}本、点 {tool.Selection.Points.Count}つ";
                List<string> choices = TypesOf(tool);
                types.choices = choices.Prepend("").ToList();
                types.SetValueWithoutNotify("");
                types.style.display = Display(choices.Count > 1);

                int count = tool.Component.Index.Overlaps.Count(overlap =>
                    tool.Selection.RoadIds.Contains(overlap.FirstRoadId)
                    || tool.Selection.RoadIds.Contains(overlap.SecondRoadId));
                overlaps.text = $"{JunctionMenu.AddOverlaps}（{count}か所）";
                overlaps.SetEnabled(count > 0);
                overlaps.style.display = Display(tool.Selection.RoadIds.Count > 0);

                RoadCorner[] selected = CornersOf(tool)
                    .Select(point => tool.Component.Network.FindRoad(point.RoadId).Corners[point.CornerIndex]).ToArray();
                corners.style.display = Display(selected.Length > 0);
                bool isSame = selected.Length > 0 && selected.All(corner =>
                    corner.Mode == CornerMode.Fixed && corner.Radius == selected[0].Radius);
                if (radius.focusController?.focusedElement is VisualElement focused && radius.Contains(focused))
                {
                    // 入力している途中の文字は、書き直さずに残す。
                    return;
                }

                radius.showMixedValue = !isSame;
                radius.SetValueWithoutNotify(isSame ? selected[0].Radius : 0);
            }

            string NameOf(string id)
            {
                RoadDrawingTool tool = Tool();
                return string.IsNullOrEmpty(id) || tool == null
                    ? "すべて"
                    : RoadDrawingSettings.TypesOf(tool.Component).FirstOrDefault(type => type.Id == id)?.Name ?? id;
            }
        }

        private static DisplayStyle Display(bool isVisible) => isVisible ? DisplayStyle.Flex : DisplayStyle.None;

        private static RoadPointId[] CornersOf(RoadDrawingTool tool) =>
            tool.Selection.Points.Where(point => !point.IsNode).ToArray();

        /// <summary>選んだものにかかわる種類。道路の並び順。</summary>
        private static List<string> TypesOf(RoadDrawingTool tool) => tool.Component.Network.Roads
            .Where(road => tool.Selection.RoadIds.Contains(road.Id) || tool.Selection.Points.Any(point => point.IsNode
                ? road.StartNodeId == point.NodeId || road.EndNodeId == point.NodeId
                : road.Id == point.RoadId))
            .Select(road => road.TypeId).Distinct().ToList();
    }
}
