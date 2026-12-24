using System;
using System.Collections.Generic;

namespace RoadGenerator.Core
{
    /// <summary>引いている道路の横に、同じ間隔で並ぶもう1本を作る。</summary>
    internal static class ParallelLine
    {
        private const double SmallestGap = 0.01;
        private const double ShortestFreeCurve = 0.5;

        /// <param name="main">引いている線だけで作った、1本目の道路。</param>
        /// <param name="plan">1本目の中心線。角の半径を、2本目の半径の基準にする。</param>
        /// <param name="gap">中心線どうしの間隔。正なら右、負なら左。</param>
        /// <returns>間隔が使えないか、1本目がほぼ真後ろへ折り返していれば false。</returns>
        public static bool TryBuild(
            Vec3 start, IReadOnlyList<RoadCorner> main, Vec3 end, PlanCurve plan, double gap,
            out Vec3 secondStart, out List<RoadCorner> corners, out Vec3 secondEnd)
        {
            corners = new List<RoadCorner>();
            secondStart = start;
            secondEnd = end;
            if (!Vec3.IsNumber(gap) || Math.Abs(gap) < SmallestGap)
            {
                return false;
            }

            Vec2 previous = start.Plan;
            Vec2? firstRight = null;
            Vec2 right = default;
            foreach (SolvedCorner solved in plan.Corners)
            {
                if (solved.IsFolded)
                {
                    return false;
                }

                right = RightOf(previous, solved.Position);
                firstRight ??= right;
                Vec2 nextRight = right.Rotate(solved.Turn);

                // 前後の区間をずらした線の交点。
                Vec2 miter = (right + nextRight) * (gap / (1 + Vec2.Dot(right, nextRight)));
                RoadCorner source = main[solved.Index];
                var position = new Vec3(solved.Position + miter, source.Position.Y);
                corners.Add(
                    (source.Mode == CornerMode.Free ? CreateFree(position, source, solved, gap) : null)
                    ?? CreateCorner(position, solved.Radius + Math.Sign(solved.Turn) * gap));
                previous = solved.Position;
            }

            right = RightOf(previous, end.Plan);
            secondStart = new Vec3(start.Plan + (firstRight ?? right) * gap, start.Y);
            secondEnd = new Vec3(end.Plan + right * gap, end.Y);
            return true;
        }

        private static Vec2 RightOf(Vec2 from, Vec2 to) => (to - from).Normalized().Left() * -1;

        /// <summary>制御点で直した角を、同じ形のまま、外側なら伸ばし、内側なら縮める。</summary>
        /// <returns>内側で、カーブを作る長さが残らなければ null。</returns>
        private static RoadCorner CreateFree(Vec3 position, RoadCorner source, SolvedCorner solved, double gap)
        {
            double shift = Math.Tan(solved.Turn / 2) * gap;
            double start = solved.StartLength + shift;
            double end = solved.EndLength + shift;
            if (solved.StartLength <= 0 || start < ShortestFreeCurve || end < ShortestFreeCurve)
            {
                return null;
            }

            RoadCorner corner = source.Clone();
            corner.Position = position;
            corner.StartLength = start;
            corner.StartHandle = solved.StartHandle * start / solved.StartLength;
            corner.EndHandle = solved.EndHandle * end / solved.EndLength;
            corner.EndLength = end;
            return corner;
        }

        private static RoadCorner CreateCorner(Vec3 position, double radius) =>
            Vec3.IsNumber(radius) && radius > 0
                ? new RoadCorner { Position = position, Mode = CornerMode.Fixed, Radius = radius }
                : new RoadCorner { Position = position };
    }
}
