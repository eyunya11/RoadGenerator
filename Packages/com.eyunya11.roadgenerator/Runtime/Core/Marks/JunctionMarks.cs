using System;
using System.Collections.Generic;
using System.Linq;

namespace RoadGenerator.Core
{
    /// <summary>交差点の中に引く線。</summary>
    public static class JunctionMarks
    {
        /// <summary>縞を探すとき、車道の縁を越えて調べる幅（m）。</summary>
        private const double Beyond = 10;

        private const double Tolerance = 1e-6;

        /// <returns>先のものほど優先して塗る。</returns>
        public static IReadOnlyList<RoadMark> Create(Junction junction, MeshQuality quality) =>
            Create(new JunctionParts(junction, quality)).Select(mark => mark.MoveBy(junction.Position.Plan)).ToArray();

        /// <returns>位置は、メッシュの原点から測る。</returns>
        internal static IReadOnlyList<RoadMark> Create(JunctionParts parts)
        {
            var marks = new List<RoadMark>();
            if (!parts.Quality.Lines)
            {
                return marks;
            }

            JunctionOutline outline = parts.Outline;
            Vec2 toLocal = parts.Origin.Plan * -1;
            Vec2[] ring = parts.Edges.SelectMany(edge => edge.Points).Select(point => point.Plan).ToArray();
            foreach (JunctionArm mouth in outline.Mouths)
            {
                MouthLayout layout = outline.Equipment.LayoutOf(mouth);
                if (layout.Equipment.HasCrosswalk)
                {
                    marks.AddRange(CreateCrosswalk(mouth, layout, ring, toLocal).Select(mark => mark.MoveBy(toLocal)));
                }

                if (layout.Equipment.HasStopLine)
                {
                    marks.AddRange(StopLineMarks.Create(
                        mouth.Road.Shape, layout.StopLineStart, layout.StopLineEnd, layout.EntryLanes)
                        .Select(mark => mark.MoveBy(toLocal)));
                }

                // 口をまたぐ文字は、道路のほうでも同じものを引く。
                if (parts.Quality.RoadText && layout.TextStart != null
                    && (outline.MouthDistance(mouth) - layout.TextStart.Value) * mouth.Sign > Tolerance)
                {
                    marks.AddRange(RoadExtrasFinder.TextsAt(mouth.Road.Shape, layout)
                        .Select(mark => mark.MoveBy(toLocal)));
                }
            }

            bool runsThrough = JunctionLines.RunThrough(outline) && AddThroughLines(marks, parts);
            foreach (JunctionArm mouth in outline.Mouths)
            {
                double end = JunctionLines.EndAt(outline, mouth);
                double distance = outline.MouthDistance(mouth);
                bool isMain = mouth == outline.Main?.First || mouth == outline.Main?.Second;
                if (Math.Abs(distance - end) > Tolerance && !(runsThrough && isMain))
                {
                    var path = new LinePath();
                    path.AddRoad(parts.StretchOf(mouth), end, distance);
                    marks.AddRange(path.Create(_ => true, false, true));
                }
            }

            return marks;
        }

        /// <summary>縞は、横断歩道の幅の真ん中で縁石に当たる所まで並べる。</summary>
        private static IEnumerable<RoadMark> CreateCrosswalk(
            JunctionArm mouth, MouthLayout layout, Vec2[] ring, Vec2 toLocal)
        {
            RoadShape shape = mouth.Road.Shape;
            double width = layout.Sign * layout.CrosswalkWidth;
            return CrosswalkMarks.Create(shape, layout.CrosswalkStartAt, width, ReachTo(1), ReachTo(-1));

            double ReachTo(int side)
            {
                double reach = 0;
                for (double next = CrosswalkMarks.Step; next < mouth.Road.Half + Beyond; next += CrosswalkMarks.Step)
                {
                    double left = side * next;
                    Vec2 middle = shape.Plan.PointAt(layout.CrosswalkStartAt(left) + width / 2).Offset(left);
                    if (!PolygonFiller.Contains(ring, middle + toLocal))
                    {
                        break;
                    }

                    reach = next;
                }

                // 端数の誤差で、最後の縞を落とさないようにする。
                return reach + Tolerance;
            }
        }

        /// <summary>主の道路の線を、口から口まで引く。</summary>
        /// <returns>面が曲線で通っておらず、引けなければ false。</returns>
        private static bool AddThroughLines(List<RoadMark> marks, JunctionParts parts)
        {
            JunctionOutline outline = parts.Outline;
            (JunctionArm first, JunctionArm second) = outline.Main.Value;
            JunctionStretch start = parts.StretchOf(first);
            JunctionStretch end = parts.StretchOf(second);
            double from = outline.MouthDistance(first);
            double to = outline.MouthDistance(second);
            var path = new LinePath();
            double length;
            if (start == end)
            {
                path.AddRoad(start, from, to);
                length = Math.Abs(to - from);
            }
            else if (parts.Surface.Curve is JunctionMainCurve curve)
            {
                path.AddRoad(start, from, curve.Leave);
                path.AddCurve(curve.Rows, start, curve.Leave, -first.Sign);
                path.AddRoad(end, curve.Arrive, to);
                length = path.Length;
            }
            else
            {
                return false;
            }

            AddBreak(first, distance => Math.Abs(from - distance));
            AddBreak(second, distance => length - Math.Abs(to - distance));

            // 枝道のある側の外側線は、口で終わる。
            bool hasLeft = outline.Sides.Any(side => side.Start == first && side.End == second);
            bool hasRight = outline.Sides.Any(side => side.Start == second && side.End == first);
            marks.AddRange(path.Create(line => !line.IsEdge || (line.Left > 0 ? hasLeft : hasRight), true, true));
            return true;

            // 横断歩道から、停止線を引くとした場所までは、中央線と車線の線を消す。
            void AddBreak(JunctionArm mouth, Func<double, double> placeOf)
            {
                MouthLayout layout = outline.Equipment.LayoutOf(mouth);
                if (layout.Equipment.HasCrosswalk)
                {
                    double near = placeOf(layout.CrosswalkInnerEnd(mouth.Road.Half));
                    double far = placeOf(layout.StopLineEnd);
                    path.AddBreak(Math.Min(near, far), Math.Max(near, far));
                }
            }
        }
    }
}
