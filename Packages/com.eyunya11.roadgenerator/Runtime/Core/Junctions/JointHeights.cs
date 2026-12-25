using System;
using System.Collections.Generic;
using System.Linq;

namespace RoadGenerator.Core
{
    /// <summary>
    /// 主の道路を交わる所で分けると、相手の道路の途中に付く端になる。
    /// 相手の道路が元の高さへ戻ると、主だった道路も一緒に動くので、交わりの高さを、相手の道路の高さの点として残す。
    /// </summary>
    internal static class JointHeights
    {
        private const double SamePoint = 0.01;
        private const double SameHeight = 1e-4;

        /// <summary>坂の始まり、平らな所の端、真ん中、平らな所の端、坂の終わり。</summary>
        private const int Reach = 2;

        /// <param name="other">主でないほうの道路。主なら、高さは変わらないので、何もしない。</param>
        public static void Keep(RoadNetwork network, RoadCrossing crossing, Road other, IRoadTypeSource types)
        {
            double distance = crossing.FirstRoadId == other.Id ? crossing.FirstDistance : crossing.SecondDistance;
            RoadShape shape = RoadShapeBuilder.Build(network, other, types);
            RoadShape unmatched = RoadShapeBuilder.Build(network, other, types, false);
            if (shape == null
                || Math.Abs(shape.Heights.HeightAt(distance) - unmatched.Heights.HeightAt(distance)) <= SameHeight)
            {
                return;
            }

            IReadOnlyList<(double Distance, double Height, double HalfLength)> points = shape.Heights.Points;
            int middle = points.ToList().FindIndex(point => Math.Abs(point.Distance - distance) <= SamePoint);
            if (middle < 0)
            {
                return;
            }

            for (int i = Math.Max(1, middle - Reach); i <= Math.Min(points.Count - 2, middle + Reach); i++)
            {
                (double place, double height, _) = points[i];
                if (!other.Heights.Any(old => Math.Abs(old.Distance - place) <= SamePoint))
                {
                    other.Heights.Add(new RoadHeight { Distance = place, Height = height });
                }
            }
        }

        /// <summary>分けた所をまとめ、また主の道路になったら、残した高さを消す。</summary>
        /// <param name="joined">まとめた道路。</param>
        /// <param name="host">端が付いていた道路。</param>
        /// <param name="node">付いていた端。</param>
        /// <returns>消したか。</returns>
        public static bool Release(
            RoadNetwork network, Road joined, Road host, RoadNode node, IRoadTypeSource types)
        {
            var crossing = new RoadCrossing { FirstRoadId = joined.Id, SecondRoadId = host.Id };
            List<RoadHeight> heights = host.Heights.OrderBy(height => height.Distance).ToList();
            int middle = heights.FindIndex(height =>
                Math.Abs(height.Distance - node.OnRoadDistance) <= SamePoint && IsAtNode(height));
            if (middle < 0 || !MainRoad.IsFirstMain(network, crossing, types))
            {
                return false;
            }

            int first = middle > 0 && IsAtNode(heights[middle - 1]) ? middle - 1 : middle;
            int last = middle + 1 < heights.Count && IsAtNode(heights[middle + 1]) ? middle + 1 : middle;
            RoadHeight[] slopes = { heights.ElementAtOrDefault(first - 1), heights.ElementAtOrDefault(last + 1) };
            host.Heights = host.Heights.Except(heights.GetRange(first, last - first + 1)).ToList();
            foreach (RoadHeight slope in slopes.Where(slope => slope != null))
            {
                // 坂の終わりは、元の高さの線の上にあるので、消しても形が変わらない。
                List<RoadHeight> kept = host.Heights;
                host.Heights = kept.Where(height => height != slope).ToList();
                RoadShape shape = RoadShapeBuilder.Build(network, host, types, false);
                var line = new HeightLine(shape.Heights.Points.Select(point => (point.Distance, point.Height)));
                if (Math.Abs(line.At(slope.Distance) - slope.Height) > SameHeight)
                {
                    host.Heights = kept;
                }
            }

            return true;

            bool IsAtNode(RoadHeight height) => Math.Abs(height.Height - node.Position.Y) <= SameHeight;
        }
    }
}
