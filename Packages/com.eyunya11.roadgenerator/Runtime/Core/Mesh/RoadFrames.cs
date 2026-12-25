using System;
using System.Collections.Generic;
using System.Linq;

namespace RoadGenerator.Core
{
    /// <summary>断面を置く場所を並べる。とがる角では、断面どうしが交わらないように幅を狭める。</summary>
    internal static class RoadFrames
    {
        private const double Parallel = 1e-12;

        /// <summary>とがる角の手前と先で、幅の変わり方が変わる距離。</summary>
        public static IEnumerable<double> TaperDistances(PlanCurve plan, double leftWidth, double rightWidth) =>
            WidthTaper.Find(plan, leftWidth, rightWidth)
                .SelectMany(taper => taper.Breaks(taper.IsLeft ? leftWidth : rightWidth));

        public static RoadFrame[] Create(
            RoadShape shape, double[] distances, double leftWidth, double rightWidth) =>
            Create(shape, distances, leftWidth, rightWidth, shape.PointAt(0).Position);

        /// <param name="origin">メッシュの原点。</param>
        public static RoadFrame[] Create(
            RoadShape shape, double[] distances, double leftWidth, double rightWidth, Vec3 origin)
        {
            var points = new RoadPoint[distances.Length];
            var left = new double[distances.Length];
            var right = new double[distances.Length];
            for (int i = 0; i < distances.Length; i++)
            {
                points[i] = shape.PointAt(distances[i]);
                left[i] = double.PositiveInfinity;
                right[i] = double.PositiveInfinity;
            }

            LimitByCorners(WidthTaper.Find(shape.Plan, leftWidth, rightWidth), distances, left, right);
            LimitByNeighbours(points, left, right);

            var frames = new RoadFrame[distances.Length];
            for (int i = 0; i < frames.Length; i++)
            {
                frames[i] = new RoadFrame(
                    distances[i], points[i].Position - origin, points[i].Direction, points[i].Grade, left[i], right[i]);
            }

            return frames;
        }

        /// <summary>角の前後の直線を、角の二等分線で止める。</summary>
        private static void LimitByCorners(
            IEnumerable<WidthTaper> tapers, double[] distances, double[] left, double[] right)
        {
            foreach (WidthTaper taper in tapers)
            {
                double[] limits = taper.IsLeft ? left : right;
                for (int i = 0; i < distances.Length; i++)
                {
                    limits[i] = Math.Min(limits[i], taper.LimitAt(distances[i]));
                }
            }
        }

        /// <summary>隣の断面と交わる所で止める。</summary>
        private static void LimitByNeighbours(RoadPoint[] points, double[] left, double[] right)
        {
            for (int i = 0; i + 1 < points.Length; i++)
            {
                Vec2 first = points[i].Direction.Left();
                Vec2 second = points[i + 1].Direction.Left();
                double cross = Vec2.Cross(first, second);
                if (Math.Abs(cross) < Parallel)
                {
                    continue;
                }

                Vec2 gap = points[i + 1].Position.Plan - points[i].Position.Plan;
                double onFirst = Vec2.Cross(gap, second) / cross;
                double onSecond = Vec2.Cross(gap, first) / cross;
                if (onFirst > 0 && onSecond > 0)
                {
                    left[i] = Math.Min(left[i], onFirst);
                    left[i + 1] = Math.Min(left[i + 1], onSecond);
                }
                else if (onFirst < 0 && onSecond < 0)
                {
                    right[i] = Math.Min(right[i], -onFirst);
                    right[i + 1] = Math.Min(right[i + 1], -onSecond);
                }
            }
        }
    }
}
