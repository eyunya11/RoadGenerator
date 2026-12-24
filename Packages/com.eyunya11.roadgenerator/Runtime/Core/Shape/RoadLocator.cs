using System;
using System.Collections.Generic;

namespace RoadGenerator.Core
{
    /// <summary>道路の上で、ある位置に対応する場所を探す。道路が自分と交差していても、別の場所へ飛ばないようにする。</summary>
    internal static class RoadLocator
    {
        // 元の距離から1 mずれることを、位置が0.1 m離れることと同じに扱う。
        private const double DistanceWeight = 0.1;
        private const double AtEnd = 1e-9;

        /// <param name="expected">元の場所にあたる距離の候補。空なら、近さだけで選ぶ。</param>
        /// <returns>始点から測った距離。</returns>
        public static double Find(RoadShape shape, Vec3 position, IReadOnlyList<double> expected) =>
            Find(shape, position, expected, 0, shape.Plan.Segments.Count - 1);

        /// <summary>点を、付いている道路の上に置く。</summary>
        /// <param name="node">位置と、道路に沿った距離を書き換える。</param>
        /// <returns>置く所がなければ false。点は変えない。</returns>
        public static bool TryPlace(
            RoadNode node, Road host, RoadShape shape, Vec3 position, IReadOnlyList<double> expected)
        {
            // 自分自身に付いている端は、その端がある部品を除いて探す。除かないと、端そのものが見つかる。
            int first = host.StartNodeId == node.Id ? 1 : 0;
            int last = shape.Plan.Segments.Count - (host.EndNodeId == node.Id ? 2 : 1);
            if (first > last)
            {
                return false;
            }

            node.OnRoadDistance = Find(shape, position, expected, first, last);
            node.Position = shape.PointAt(node.OnRoadDistance).Position;
            return true;
        }

        private static double Find(
            RoadShape shape, Vec3 position, IReadOnlyList<double> expected, int first, int last)
        {
            IReadOnlyList<PlanSegment> segments = shape.Plan.Segments;
            var distances = new double[segments.Count];
            var gaps = new double[segments.Count];
            int best = first;
            double bestScore = double.PositiveInfinity;
            for (int i = first; i <= last; i++)
            {
                distances[i] = segments[i].StartDistance + segments[i].NearestAlong(position.Plan);
                gaps[i] = (shape.PointAt(distances[i]).Position - position).Length;
                double score = gaps[i] + DistanceWeight * Shift(distances[i], expected);
                if (score < bestScore)
                {
                    best = i;
                    bestScore = score;
                }
            }

            // 部品の端が選ばれたら、続きの部品にもっと近い所がないかを見る。
            while (best < last && distances[best] >= segments[best].EndDistance - AtEnd && gaps[best + 1] < gaps[best])
            {
                best++;
            }

            while (best > first && distances[best] <= segments[best].StartDistance + AtEnd && gaps[best - 1] < gaps[best])
            {
                best--;
            }

            return distances[best];
        }

        private static double Shift(double distance, IReadOnlyList<double> expected)
        {
            if (expected.Count == 0)
            {
                return 0;
            }

            double shift = double.PositiveInfinity;
            foreach (double candidate in expected)
            {
                shift = Math.Min(shift, Math.Abs(distance - candidate));
            }

            return shift;
        }
    }
}
