using System;
using System.Collections.Generic;
using System.Linq;
using RoadGenerator.Core;
using RoadGenerator.UnityRuntime;
using UnityEditor;
using UnityEngine;

namespace RoadGenerator.UnityEditorTools
{
    /// <summary>道路を右クリックしたときのメニュー。</summary>
    public static class RoadMenu
    {
        private static readonly double[] Radii = { 10, 15, 20, 30, 50, 100 };

        /// <summary>メニューを画面に出す処理。テストで差し替える。</summary>
        public static Action<IReadOnlyList<RoadMenuItem>> Present { get; set; } = ShowMenu;

        /// <summary>右クリックしたものが選ばれていなければ、それだけを選んでから、メニューを出す。</summary>
        public static void Show(RoadDrawingTool tool, RoadGrip grip)
        {
            RoadNetwork network = tool.Component.Network;
            if (!tool.Selection.Contains(network, grip))
            {
                if (grip.Kind == GripKind.Line)
                {
                    tool.Selection.SelectRoad(network, grip.RoadId);
                }
                else
                {
                    tool.Selection.Select(network, grip.Point);
                }
            }

            Present(Items(tool, grip));
        }

        public static IReadOnlyList<RoadMenuItem> Items(RoadDrawingTool tool, RoadGrip grip)
        {
            RoadNetworkComponent component = tool.Component;
            RoadNetwork network = component.Network;
            Road road = network.FindRoad(grip.RoadId);
            int[] roads = RoadsFor(tool.Selection, grip);
            var items = new List<RoadMenuItem>();
            items.AddRange(RoadDrawingSettings.TypesOf(component).Select(type => new RoadMenuItem(
                $"種類/{DrawingText.InMenu(type.Name)}",
                () => Run(tool, "種類を替える", editor => RoadEditing.SetType(editor, roads, type.Id)),
                type.Id == road.TypeId)));

            // 左右が同じ道路は、入れ替えても見た目が変わらない。
            int[] uneven = roads.Where(id =>
                component.TypeSource.Find(network.FindRoad(id).TypeId)?.IsSymmetric == false).ToArray();
            items.Add(new RoadMenuItem(
                "左右を入れ替える",
                () => SwapSides(tool, uneven),
                isEnabled: uneven.Length > 0));

            if (grip.Kind == GripKind.End)
            {
                // 閉じた輪では、1本の道路の両端が同じ点になる。
                int id = grip.Point.NodeId;
                bool isJoined = network.FindNode(id).OnRoadId != 0
                    || network.Roads.Sum(other =>
                        (other.StartNodeId == id ? 1 : 0) + (other.EndNodeId == id ? 1 : 0)) > 1;
                items.Add(new RoadMenuItem("切り離す", () => Detach(tool, grip), isEnabled: isJoined));
                items.Add(new RoadMenuItem(
                    "1本につなぐ", () => Run(tool, "1本につなぐ", editor => editor.Join(id)),
                    isEnabled: new RoadNetworkEditor(network, component.TypeSource).CanJoin(id)));
            }
            else
            {
                // 制御点で直したカーブの上は、角の扱いになるので、ここには来ない。
                if (grip.Kind == GripKind.Line || grip.Kind == GripKind.Curve)
                {
                    items.Add(new RoadMenuItem("ここで分ける", () => Split(tool, grip)));
                }

                if (grip.Kind != GripKind.Line)
                {
                    AddCornerItems(tool, grip, road.Corners[grip.CornerIndex], items);
                }
            }

            items.Add(new RoadMenuItem(
                roads.Length > 1 ? $"道路を消す（{roads.Length}本）" : "道路を消す",
                () => Run(tool, "道路を消す", editor => RoadEditing.RemoveRoads(editor, roads))));
            return items;
        }

        private static void AddCornerItems(
            RoadDrawingTool tool, RoadGrip grip, RoadCorner corner, List<RoadMenuItem> items)
        {
            RoadNetworkComponent component = tool.Component;
            RoadPointId[] corners = tool.Selection.Points.Contains(grip.Point)
                ? tool.Selection.Points.Where(point => !point.IsNode).ToArray()
                : new[] { grip.Point };

            items.Add(RadiusItem("いつも最大", null, corner.Mode == CornerMode.Largest));
            items.AddRange(Radii.Select(radius => RadiusItem(
                $"{radius:F0} m", radius,
                corner.Mode == CornerMode.Fixed && Math.Abs(corner.Radius - radius) < 0.005)));

            if (corner.Mode == CornerMode.Free)
            {
                items.Add(new RoadMenuItem("元のカーブに戻す", () => Run(
                    tool, "元のカーブに戻す", editor => RoadEditing.EndFree(editor, grip.Point))));
            }
            else
            {
                bool canBegin = RoadEditing.Preview(
                    component.Network, component.TypeSource,
                    editor => RoadEditing.BeginFree(editor, grip.Point)).Error == EditError.None;
                items.Add(new RoadMenuItem("カーブを細かく直す", () => BeginFree(tool, grip), isEnabled: canBegin));
            }

            items.Add(new RoadMenuItem(
                corners.Length > 1 ? $"角を消す（{corners.Length}つ）" : "角を消す",
                () => Run(tool, "角を消す", editor => RoadEditing.RemoveCorners(editor, corners))));

            RoadMenuItem RadiusItem(string name, double? radius, bool isChecked) => new RoadMenuItem(
                $"半径/{name}",
                () => Run(tool, "半径を変える", editor => RoadEditing.SetRadius(editor, corners, radius)), isChecked);
        }

        /// <summary>右クリックした道路が選んだものに入っていれば、選んだ道路すべて。そうでなければ、角を選んだ道路も含める。</summary>
        private static int[] RoadsFor(RoadSelection selection, RoadGrip grip) =>
            selection.RoadIds.Contains(grip.RoadId)
                ? selection.RoadIds.ToArray()
                : selection.Points.Where(point => !point.IsNode).Select(point => point.RoadId)
                    .Append(grip.RoadId).Distinct().ToArray();

        private static void SwapSides(RoadDrawingTool tool, int[] roads)
        {
            if (Run(tool, "左右を入れ替える", editor => RoadEditing.Reverse(editor, roads)))
            {
                // 角の並び順が逆になるので、選んだままだと別の角を指す。
                roads.ToList().ForEach(tool.Selection.RemoveCorners);
                tool.Refresh();
            }
        }

        private static void BeginFree(RoadDrawingTool tool, RoadGrip grip)
        {
            if (Run(tool, "カーブを細かく直す", editor => RoadEditing.BeginFree(editor, grip.Point)))
            {
                // 制御点は、その角だけを選んでいるときに出る。
                tool.Selection.Select(tool.Component.Network, grip.Point);
                tool.Refresh();
            }
        }

        private static void Split(RoadDrawingTool tool, RoadGrip grip)
        {
            RoadShape shape = tool.Component == null ? null : tool.Component.Index.Shape(grip.RoadId);
            if (shape == null)
            {
                return;
            }

            double distance = shape.Plan.Nearest(grip.Position.Plan).Distance;
            int made = 0;
            bool isDone = Run(tool, "道路を分ける", editor =>
            {
                EditResult result = editor.Split(grip.RoadId, distance);
                made = result.RoadId;
                return result;
            });
            if (isDone)
            {
                tool.Selection.Select(
                    tool.Component.Network,
                    RoadPointId.Node(tool.Component.Network.FindRoad(made).StartNodeId));
                tool.Refresh();
            }
        }

        private static void Detach(RoadDrawingTool tool, RoadGrip grip)
        {
            Road road = tool.Component.Network.FindRoad(grip.RoadId);
            bool isStart = road != null && road.StartNodeId == grip.Point.NodeId;
            if (Run(tool, "切り離す", editor => editor.Detach(grip.Point.NodeId, grip.RoadId)))
            {
                // 相手の端と重なっているので、続けてつかめるように選んでおく。
                road = tool.Component.Network.FindRoad(grip.RoadId);
                tool.Selection.Select(
                    tool.Component.Network, RoadPointId.Node(isStart ? road.StartNodeId : road.EndNodeId));
                tool.Refresh();
            }
        }

        private static bool Run(RoadDrawingTool tool, string undoName, Func<RoadNetworkEditor, EditResult> edit)
        {
            // メニューを開いている間に、道具が替わっていることがある。
            if (RoadDrawingTool.Active != tool || tool.Component == null || !tool.Component.CanEdit)
            {
                return false;
            }

            bool isDone = tool.Commit(undoName, edit);
            tool.Refresh();
            return isDone;
        }

        private static void ShowMenu(IReadOnlyList<RoadMenuItem> items)
        {
            // 同じ名前の種類が2つあっても、両方出す。
            var menu = new GenericMenu { allowDuplicateNames = true };
            foreach (RoadMenuItem item in items)
            {
                var content = new GUIContent(item.Path);
                if (item.IsEnabled)
                {
                    menu.AddItem(content, item.IsChecked, () => item.Run());
                }
                else
                {
                    menu.AddDisabledItem(content, item.IsChecked);
                }
            }

            menu.ShowAsContext();
        }
    }
}
