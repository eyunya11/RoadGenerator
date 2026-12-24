using System;
using System.Collections.Generic;

namespace RoadGenerator.Core
{
    /// <summary>断面を置く場所を並べる。とがる角では、断面どうしが交わらないように幅を狭める。</summary>
    internal static class RoadFrames
    {
        private const double Parallel = 1e-12;
        private const double JustInside = 1e-7;

        /// <summary>とがる角の手前と先で、幅を狭め始める距離。</summary>
        public static IEnumerable<double> TaperDistances(PlanCurve plan, double leftWidth, double rightWidth)
        {
            foreach (SolvedCorner corner in plan.Corners)
            {
                double width = corner.Turn > 0 ? leftWidth : rightWidth;
                (double start, double end) = JointRadii(plan, corner);
                if (start < width)
                {
                    yield return corner.StartDistance - (width - start) * Slope(corner);
                }

                if (end < width)
                {
                    yield return corner.EndDistance + (width - end) * Slope(corner);
                }
            }
        }

        public static RoadFrame[] Create(RoadShape shape, double[] distances)
        {
            Vec3 origin = shape.PointAt(0).Position;
            var points = new RoadPoint[distances.Length];
            var left = new double[distances.Length];
            var right = new double[distances.Length];
            for (int i = 0; i < distances.Length; i++)
            {
                points[i] = shape.PointAt(distances[i]);
                left[i] = double.PositiveInfinity;
                right[i] = double.PositiveInfinity;
            }

            LimitByCorners(shape.Plan, distances, left, right);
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
        private static void LimitByCorners(PlanCurve plan, double[] distances, double[] left, double[] right)
        {
            foreach (SolvedCorner corner in plan.Corners)
            {
                double[] limits = corner.Turn > 0 ? left : right;
                (double start, double end) = JointRadii(plan, corner);
                double slope = Slope(corner);
                for (int i = 0; i < distances.Length; i++)
                {
                    if (distances[i] <= corner.StartDistance)
                    {
                        limits[i] = Math.Min(limits[i], start + (corner.StartDistance - distances[i]) / slope);
                    }
                    else if (distances[i] >= corner.EndDistance)
                    {
                        limits[i] = Math.Min(limits[i], end + (distances[i] - corner.EndDistance) / slope);
                    }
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

        /// <summary>カーブの始まりと終わりの半径。カーブがなければ無限大。</summary>
        private static (double Start, double End) JointRadii(PlanCurve plan, SolvedCorner corner)
        {
            if (corner.EndDistance - corner.StartDistance <= JustInside * 2)
            {
                return (double.PositiveInfinity, double.PositiveInfinity);
            }

            return (Radius(plan, corner, corner.StartDistance + JustInside),
                Radius(plan, corner, corner.EndDistance - JustInside));
        }

        private static double Radius(PlanCurve plan, SolvedCorner corner, double distance)
        {
            double curvature = plan.PointAt(distance).Curvature * Math.Sign(corner.Turn);
            return curvature > 0 ? 1 / curvature : double.PositiveInfinity;
        }

        /// <summary>内側の点が1 m外へ出るまでに、直線に沿って離れる長さ。</summary>
        private static double Slope(SolvedCorner corner) =>
            Math.Tan(Math.Min(Math.Abs(corner.Turn), PlanSolver.SharpestTurn) / 2);
    }
}
