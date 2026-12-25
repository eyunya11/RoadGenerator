using System.Collections.Generic;
using System.Linq;
using RoadGenerator.Core;
using RoadGenerator.UnityRuntime;
using UnityEditor;
using UnityEngine;

namespace RoadGenerator.UnityEditorTools
{
    /// <summary>案内線、置いた点、マウスの横の文字、警告の印を描く。</summary>
    internal static class DrawingGuides
    {
        private const float DotSize = 0.05f;
        private const float PastSnap = 15;
        private const float DashSize = 4;
        private const float LabelSpace = 2;
        private static readonly Vector2 LabelOffset = new Vector2(18, 18);
        private static readonly Color LineColor = new Color(0.2f, 0.75f, 1);
        private static readonly Color GuideColor = new Color(1, 0.85f, 0.2f);
        private static readonly Color WarningColor = new Color(1, 0.45f, 0.15f);

        private static GUIStyle _box;

        /// <summary>Sceneの画面を描いている途中（Repaint）に呼ぶ。</summary>
        public static void Draw(RoadDrawingTool tool, RoadNetworkComponent component, double heightOffset)
        {
            using (new Handles.DrawingScope(component.transform.localToWorldMatrix))
            {
                List<Vector3> line = tool.Points.Select(point => point.ToVector3()).ToList();

                // 角や制御点の上のクリックでは、引き始めない。
                RoadGrip hover = tool.Hover;
                bool isOnGrip = hover != null && (hover.Kind == GripKind.Corner || hover.Kind >= GripKind.FreeStart)
                    && SceneAim.IsOn(component, hover.Position, Event.current.mousePosition);
                string hint = hover == null ? "" : $"ドラッグ: {DrawingText.GripHint(hover.Kind)}";
                SnapResult snap = isOnGrip ? null : tool.Snap;
                if (snap != null)
                {
                    DrawSnapLines(snap);
                    line.Add(snap.Position.ToVector3());
                    if (snap.RoadId == 0 && heightOffset != 0)
                    {
                        // 地面からどれだけ離れているかを見せる。
                        Handles.color = LineColor;
                        Handles.DrawDottedLine(
                            line[line.Count - 1], line[line.Count - 1] + Vector3.down * (float)heightOffset, DashSize);
                    }
                }

                Handles.color = LineColor;
                Handles.DrawAAPolyLine(3, line.ToArray());
                foreach (Vector3 point in line)
                {
                    DrawDot(point);
                }

                var used = new List<Rect>();
                if (snap != null)
                {
                    string name = DrawingText.Snap(snap.Kind, snap.Second);
                    string label = DrawingText.Label(tool.Preview, heightOffset);
                    string error = tool.Preview?.Error == EditError.UnknownType
                        ? DrawingText.Error(EditError.UnknownType) : "";
                    DrawText(
                        snap.Position.ToVector3(),
                        string.Join("\n", new[] { name, label, hint, error }.Where(text => text != "")), Color.white, used);
                }

                if (isOnGrip)
                {
                    DrawText(hover.Position.ToVector3(), hint, Color.white, used);
                }

                DrawOverlaps(tool, component, used);
                if (tool.Preview != null)
                {
                    DrawWarnings(tool.Preview.Warnings, used);
                }
            }
        }

        /// <summary>交差点になっていない重なりに、印を付ける。</summary>
        private static void DrawOverlaps(RoadDrawingTool tool, RoadNetworkComponent component, List<Rect> used)
        {
            foreach (RoadOverlap overlap in component.Index.Overlaps)
            {
                Vec3 position = component.Index.Shape(overlap.FirstRoadId).PointAt(overlap.Meeting.FirstDistance).Position;
                Handles.color = WarningColor;
                DrawDot(position.ToVector3());
                if (tool.Points.Count == 0 && SceneAim.IsOn(component, position, Event.current.mousePosition))
                {
                    DrawText(position.ToVector3(), DrawingText.Overlap, WarningColor, used);
                }
            }
        }

        internal static void DrawSnapLines(SnapResult snap)
        {
            Handles.color = GuideColor;
            Vector3 end = snap.Position.ToVector3();
            foreach (SnapGuide guide in snap.Guides)
            {
                Vector3 start = new Vec3(guide.Origin, snap.Position.Y).ToVector3();
                Vector3 direction = new Vec3(guide.Direction, 0).ToVector3();
                float side = Vector3.Dot(end - start, direction) < 0 ? -1 : 1;
                Handles.DrawDottedLine(start, end + direction * (side * PastSnap), DashSize);
            }
        }

        internal static void DrawWarnings(IReadOnlyList<PlacedWarning> warnings, List<Rect> used)
        {
            foreach (IGrouping<Vec3, PlacedWarning> place in warnings.GroupBy(warning => warning.Position))
            {
                Handles.color = WarningColor;
                DrawDot(place.Key.ToVector3());
                DrawText(
                    place.Key.ToVector3(),
                    string.Join("\n", place.Select(warning => DrawingText.Warning(warning.Warning))), WarningColor,
                    used);
            }
        }

        private static void DrawDot(Vector3 point) => Handles.DotHandleCap(
            0, point, Quaternion.identity, HandleUtility.GetHandleSize(point) * DotSize, EventType.Repaint);

        /// <param name="used">もう文字を描いた所。重なるときは、その上にずらす。</param>
        internal static void DrawText(Vector3 point, string text, Color color, List<Rect> used)
        {
            Vector3 position = HandleUtility.WorldToGUIPointWithDepth(point);
            if (text == "" || position.z < 0)
            {
                return;
            }

            _box ??= new GUIStyle { padding = new RectOffset(6, 6, 3, 3), fontSize = 12 };
            var content = new GUIContent(text);
            var area = new Rect((Vector2)position + LabelOffset, _box.CalcSize(content));
            foreach (Rect other in used.OrderByDescending(other => other.y))
            {
                if (area.Overlaps(other))
                {
                    area.y = other.y - area.height - LabelSpace;
                }
            }

            used.Add(area);
            Handles.BeginGUI();
            EditorGUI.DrawRect(area, new Color(0, 0, 0, 0.7f));
            _box.normal.textColor = color;
            _box.Draw(area, content, false, false, false, false);
            Handles.EndGUI();
        }
    }
}
