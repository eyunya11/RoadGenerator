using System;
using System.Collections.Generic;

namespace RoadGenerator.Core
{
    /// <summary>メッシュを作るために、道路を短く分ける距離を決める。</summary>
    public static class RoadSampler
    {
        /// <summary>これより近い2つの距離は、1つにまとめる。</summary>
        internal const double SameDistance = 1e-4;

        private const double SmallestError = 0.001;
        private const int DeepestSplit = 10;

        /// <summary>となり合う断面の向きの差の上限（60度のcos）。</summary>
        private const double WidestTurn = 0.5;

        /// <param name="curveError">道路の端と、分けたあとの直線との離れの上限。</param>
        /// <param name="required">必ず分ける距離。道路の外にあるものは使わない。</param>
        public static double[] Sample(
            RoadShape shape, double curveError, double leftWidth, double rightWidth, IReadOnlyList<double> required) =>
            Sample(shape, curveError, leftWidth, rightWidth, required, 0, shape.Length);

        /// <summary>道路の一部だけを分ける。</summary>
        internal static double[] Sample(
            RoadShape shape, double curveError, double leftWidth, double rightWidth, IReadOnlyList<double> required,
            double from, double to)
        {
            double error = curveError >= SmallestError ? curveError : SmallestError;
            var keys = new List<double> { from, to };
            keys.AddRange(required);
            keys.AddRange(shape.Heights.KeyDistances);
            foreach (PlanSegment segment in shape.Plan.Segments)
            {
                keys.Add(segment.StartDistance);
            }

            keys.RemoveAll(key => !(key >= from && key <= to));
            keys.Sort();

            var distances = new List<double> { from };
            foreach (double key in keys)
            {
                double last = distances[distances.Count - 1];
                if (key - last > SameDistance && (to - key > SameDistance || key == to))
                {
                    Split(shape, error, leftWidth, rightWidth, last, key, 0, distances);
                    distances.Add(key);
                }
            }

            return distances.ToArray();
        }

        private static void Split(
            RoadShape shape, double error, double leftWidth, double rightWidth,
            double from, double to, int depth, List<double> distances)
        {
            // 端の距離ちょうどでは次の部品の値が返るので、わずかに内側で調べる。
            double inset = Math.Min(SameDistance, (to - from) / 1000);
            RoadPoint start = shape.PointAt(from + inset);
            RoadPoint end = shape.PointAt(to - inset);

            // 向きが大きく変わると、断面どうしの交わる所を正しく求められないので、必ず分ける。
            bool isRough = Vec2.Dot(start.Direction, end.Direction) < WidestTurn;
            for (int i = 1; i <= 3 && !isRough; i++)
            {
                RoadPoint point = shape.PointAt(from + (to - from) * i / 4);
                isRough = Gap(start, end, point, leftWidth) > error || Gap(start, end, point, -rightWidth) > error;
            }

            if (isRough && depth < DeepestSplit)
            {
                double middle = (from + to) / 2;
                Split(shape, error, leftWidth, rightWidth, from, middle, depth + 1, distances);
                distances.Add(middle);
                Split(shape, error, leftWidth, rightWidth, middle, to, depth + 1, distances);
            }
        }

        /// <summary>点と、両端を結ぶ直線との離れ。</summary>
        private static double Gap(RoadPoint start, RoadPoint end, RoadPoint point, double offset)
        {
            Vec3 a = Edge(start, offset);
            Vec3 line = Edge(end, offset) - a;
            Vec3 toPoint = Edge(point, offset) - a;
            double length = line.Length;
            return length > SameDistance ? Vec3.Cross(line, toPoint).Length / length : toPoint.Length;
        }

        /// <summary>道路の端。カーブの内側では、円の中心を越えない。</summary>
        internal static Vec3 Edge(RoadPoint point, double offset)
        {
            double inside = offset * point.Curvature > 1 ? 1 / point.Curvature : offset;
            return new Vec3(point.Position.Plan + point.Direction.Left() * inside, point.Position.Y);
        }
    }
}
