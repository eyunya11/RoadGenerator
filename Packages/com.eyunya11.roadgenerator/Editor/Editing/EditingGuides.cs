using System;
using System.Collections.Generic;
using System.Linq;
using RoadGenerator.Core;
using RoadGenerator.UnityRuntime;
using UnityEditor;
using UnityEngine;

namespace RoadGenerator.UnityEditorTools
{
    /// <summary>つかめる所と、選んだもの、つかんでいる間の案内を描く。</summary>
    internal static class EditingGuides
    {
        private const float EndSize = 0.055f;
        private const float CornerSize = 0.06f;
        private const float HandleSize = 0.045f;
        private const float HeightSize = 0.06f;
        private const float RoadWidth = 5;
        private const float HoverWidth = 3;
        private const double LineStep = 2;
        private const int MostSteps = 400;
        private static readonly Color HoverColor = new Color(0.2f, 0.75f, 1, 0.55f);
        private static readonly Color SelectedColor = new Color(1, 0.6f, 0.1f);
        private static readonly Color HandleColor = new Color(0.75f, 1, 0.35f);
        private static readonly Color RangeColor = new Color(1, 0.45f, 0.75f);
        private static readonly Color BoxColor = new Color(0.2f, 0.75f, 1, 0.15f);

        /// <summary>Sceneの画面を描いている途中（Repaint）に、引いていないときだけ呼ぶ。</summary>
        public static void Draw(RoadDrawingTool tool, RoadNetworkComponent component)
        {
            using (new Handles.DrawingScope(component.transform.localToWorldMatrix))
            {
                if (tool.Tidier.Preview != null)
                {
                    DrawingGuides.DrawWarnings(tool.Tidier.Preview.Warnings, new List<Rect>());
                }
                else if (tool.RangeGrabber.Handle != null)
                {
                    DrawRangeDrag(tool, component);
                }
                else if (tool.CrosswalkGrabber.IsGrabbing)
                {
                    DrawCrosswalkDrag(tool.CrosswalkGrabber.Moved, component.Index);
                }
                else if (tool.Grabber.Grip != null)
                {
                    DrawDrag(tool);
                }
                else
                {
                    DrawMarks(tool, component);
                }
            }

            if (tool.Box != null)
            {
                Handles.BeginGUI();
                Handles.DrawSolidRectangleWithOutline(tool.Box.Area, BoxColor, HoverColor);
                Handles.EndGUI();
            }
        }

        private static void DrawMarks(RoadDrawingTool tool, RoadNetworkComponent component)
        {
            if (tool.SelectedJunction.Find(component.Index) is Junction junction)
            {
                DrawMouths(component.Index, junction, tool.SelectedJunction.MouthOf(junction));
            }

            RoadSelection selection = tool.Selection;
            int hovered = tool.Hover?.RoadId ?? 0;
            if (hovered != 0 && !selection.RoadIds.Contains(hovered))
            {
                DrawRoad(component.Index, hovered, HoverColor, HoverWidth);
            }

            foreach (int id in selection.RoadIds)
            {
                DrawRoad(component.Index, id, SelectedColor, RoadWidth);
            }

            // 全部の道路に出すと見にくいので、指している道路と、選んだものだけに出す。
            IEnumerable<int> roads = component.Network.Roads.Where(road => road.Id == hovered
                || selection.RoadIds.Contains(road.Id)
                || selection.Points.Any(point => point.IsNode
                    ? point.NodeId == road.StartNodeId || point.NodeId == road.EndNodeId
                    : point.RoadId == road.Id)).Select(road => road.Id);
            foreach (int id in roads.Distinct().ToArray())
            {
                IReadOnlyList<RoadGrip> grips = RoadGripFinder.GripsOf(component.Index, id, selection);
                DrawHandleLines(grips);
                DrawHeights(component, id);
                foreach (RoadGrip grip in grips)
                {
                    bool isSelected = selection.RoadIds.Contains(id) || selection.Points.Contains(grip.Point);
                    DrawGrip(grip.Kind, grip.Position, isSelected ? SelectedColor : HoverColor);
                }
            }

            // 欄に一覧を出すのと同じとき。
            if (selection.RoadIds.Count == 1 && selection.Points.Count == 0
                && component.Network.FindRoad(selection.RoadIds.First()) is Road road)
            {
                DrawCrosswalks(tool, component);
                DrawRanges(component.Index, road, selection.RangeIndex);
                IReadOnlyList<RangeHandle> handles = RangeEditing.HandlesOf(component.Index, selection);
                DrawRangeEnds(handles.Select(handle => handle.Position));
                if (handles.Count > 0)
                {
                    string hint = tool.HoverHandle == null ? "" : "\nドラッグ: 伸び縮みさせる";
                    DrawingGuides.DrawText(
                        (tool.HoverHandle ?? handles[1]).Position.ToVector3(),
                        RangeText.Label(road.Ranges[selection.RangeIndex]) + hint, Color.white, new List<Rect>());
                }
            }
        }

        /// <summary>欄の「口」で選ぶ番号を、交差点の口に出す。</summary>
        /// <param name="selected">選んだ口の番号。すべての口なら0。</param>
        private static void DrawMouths(RoadIndex index, Junction junction, int selected)
        {
            var used = new List<Rect>();
            for (int i = 0; i < junction.Mouths.Count; i++)
            {
                JunctionMouth mouth = junction.Mouths[i];
                if (index.Shape(mouth.RoadId) is RoadShape shape)
                {
                    bool isSelected = selected == 0 || selected == i + 1;
                    Vec3 position = shape.PointAt(mouth.Distance).Position;
                    DrawGrip(GripKind.End, position, isSelected ? SelectedColor : HoverColor);
                    DrawingGuides.DrawText(
                        position.ToVector3(), $"{i + 1}", isSelected ? SelectedColor : Color.white, used);
                }
            }
        }

        private static void DrawCrosswalks(RoadDrawingTool tool, RoadNetworkComponent component)
        {
            foreach (RoadCrosswalk crosswalk in CrosswalkGrabber.CrosswalksOf(component.Network, tool.Selection))
            {
                if (CrosswalkGrabber.PositionOf(component.Index, crosswalk) is Vec3 position)
                {
                    DrawGrip(GripKind.End, position, RangeColor);
                    if (tool.HoverCrosswalk == crosswalk)
                    {
                        DrawingGuides.DrawText(
                            position.ToVector3(), "横断歩道\nドラッグ: 道路に沿って動かす", Color.white, new List<Rect>());
                    }
                }
            }
        }

        private static void DrawCrosswalkDrag(RoadCrosswalk crosswalk, RoadIndex index)
        {
            if (crosswalk != null && CrosswalkGrabber.PositionOf(index, crosswalk) is Vec3 position)
            {
                DrawGrip(GripKind.End, position, RangeColor);
                DrawingGuides.DrawText(
                    position.ToVector3(), $"横断歩道  道路の始点から {crosswalk.Distance:F1} m", Color.white, new List<Rect>());
            }
        }

        private static void DrawRoad(RoadIndex index, int roadId, Color color, float width)
        {
            RoadShape shape = index.Shape(roadId);
            if (shape != null)
            {
                DrawAlong(shape, 0, shape.Length, 0, color, width);
            }
        }

        /// <param name="offset">線の位置。中心線から左へ測る。</param>
        private static void DrawAlong(RoadShape shape, double start, double end, double offset, Color color, float width)
        {
            int count = Math.Max(1, Math.Min(MostSteps, (int)Math.Ceiling((end - start) / LineStep)));
            Handles.color = color;
            Handles.DrawAAPolyLine(width, Enumerable.Range(0, count + 1)
                .Select(i => RangeEditing.PointAt(shape, start + (end - start) * i / count, offset).ToVector3())
                .ToArray());
        }

        /// <summary>場所ごとの変更の線。選んだものは太くする。</summary>
        /// <param name="road">動かしている途中なら、できあがりの道路。</param>
        private static void DrawRanges(RoadIndex index, Road road, int selected)
        {
            RoadShape shape = index.Shape(road.Id);
            for (int i = 0; shape != null && i < road.Ranges.Count; i++)
            {
                RoadRange range = road.Ranges[i];
                double start = Math.Max(0, range.Start);
                double end = Math.Min(shape.Length, range.End);
                if (start < end)
                {
                    double offset = RangeEditing.OffsetOf(range, index.HalfWidth(road.Id));
                    DrawAlong(shape, start, end, offset, RangeColor, i == selected ? RoadWidth : HoverWidth);
                }
            }
        }

        private static void DrawRangeEnds(IEnumerable<Vec3> ends)
        {
            Handles.color = RangeColor;
            foreach (Vector3 end in ends.Select(end => end.ToVector3()))
            {
                Handles.DotHandleCap(
                    0, end, Quaternion.identity, HandleUtility.GetHandleSize(end) * EndSize, EventType.Repaint);
            }
        }

        private static void DrawRangeDrag(RoadDrawingTool tool, RoadNetworkComponent component)
        {
            RangeHandle handle = tool.RangeGrabber.Handle;
            EditPreview preview = tool.RangeGrabber.Preview;
            Road road = (preview?.Network ?? component.Network).FindRoad(handle.RoadId);
            RoadShape shape = component.Index.Shape(handle.RoadId);
            if (road == null || shape == null || handle.Index >= road.Ranges.Count)
            {
                return;
            }

            DrawRanges(component.Index, road, handle.Index);
            RoadRange range = road.Ranges[handle.Index];
            Vec3 start = RangeEditing.PointAt(shape, range.Start, handle.Offset);
            Vec3 end = RangeEditing.PointAt(shape, range.End, handle.Offset);
            DrawRangeEnds(new[] { start, end });
            DrawingGuides.DrawText(
                (handle.IsStart ? start : end).ToVector3(), RangeText.Label(range), Color.white, new List<Rect>());
        }

        /// <summary>坂の折れ点の印。つかめないので、角とは違うひし形にする。</summary>
        private static void DrawHeights(RoadNetworkComponent component, int roadId)
        {
            RoadShape shape = component.Index.Shape(roadId);
            if (shape == null)
            {
                return;
            }

            Transform camera = Camera.current.transform;
            Vector3 right = Handles.inverseMatrix.MultiplyVector(camera.right).normalized;
            Vector3 up = Handles.inverseMatrix.MultiplyVector(camera.up).normalized;
            Handles.color = HoverColor;
            foreach (RoadHeight height in component.Network.FindRoad(roadId).Heights)
            {
                Vector3 point = shape.PointAt(height.Distance).Position.ToVector3();
                float size = HandleUtility.GetHandleSize(point) * HeightSize;
                Handles.DrawAAConvexPolygon(
                    point + up * size, point + right * size, point - up * size, point - right * size);
            }
        }

        /// <summary>制御点と、カーブの端を結ぶ線。</summary>
        private static void DrawHandleLines(IReadOnlyList<RoadGrip> grips)
        {
            Handles.color = HandleColor;
            Connect(GripKind.FreeStart, GripKind.FreeStartHandle);
            Connect(GripKind.FreeEnd, GripKind.FreeEndHandle);

            void Connect(GripKind from, GripKind to)
            {
                RoadGrip start = grips.FirstOrDefault(grip => grip.Kind == from);
                RoadGrip end = grips.FirstOrDefault(grip => grip.Kind == to);
                if (start != null && end != null)
                {
                    Handles.DrawLine(start.Position.ToVector3(), end.Position.ToVector3());
                }
            }
        }

        private static void DrawGrip(GripKind kind, Vec3 position, Color color)
        {
            Vector3 point = position.ToVector3();
            float size = HandleUtility.GetHandleSize(point);
            if (kind == GripKind.End)
            {
                Handles.color = color;
                Handles.DotHandleCap(0, point, Quaternion.identity, size * EndSize, EventType.Repaint);
                return;
            }

            bool isHandle = kind >= GripKind.FreeStart;
            Vector3 toCamera = Handles.inverseMatrix.MultiplyVector(Camera.current.transform.forward);
            Handles.color = isHandle ? HandleColor : color;
            Handles.DrawSolidDisc(point, toCamera, size * (isHandle ? HandleSize : CornerSize));
        }

        private static void DrawDrag(RoadDrawingTool tool)
        {
            RoadGrabber grabber = tool.Grabber;
            RoadGrip grip = grabber.Grip;
            EditPreview preview = grabber.Preview;
            Vec3 aim = grip.Position + grabber.Offset;
            Vec3 position = aim;
            if (preview != null && preview.Error == EditError.None && preview.RoadId != 0)
            {
                // 制御点は直線の上だけ、道路に付いた端はその道路の上だけを動くので、マウスの位置とは違う。
                IReadOnlyList<RoadGrip> grips = RoadGripFinder.GripsOf(preview, grip);
                DrawHandleLines(grips);
                position = grips.FirstOrDefault(item => item.Kind == grip.Kind && item.Point.Equals(grip.Point))?.Position
                    ?? position;
            }

            if (grabber.Snap != null)
            {
                DrawingGuides.DrawSnapLines(grabber.Snap);
            }

            DrawGrip(grip.Kind, position, SelectedColor);
            var used = new List<Rect>();
            DrawingGuides.DrawText(
                aim.ToVector3(),
                DrawingText.DragLabel(preview, grip, grabber.Snap, grabber.Offset), Color.white, used);
            if (preview != null)
            {
                DrawingGuides.DrawWarnings(preview.Warnings, used);
            }
        }
    }
}
