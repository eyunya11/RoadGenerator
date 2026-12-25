using System;
using System.Collections.Generic;
using System.Linq;

namespace RoadGenerator.Core
{
    /// <summary>端、角、高さの点から、道路に沿った高さを決める。</summary>
    public static class ProfileSolver
    {
        private const double SameGrade = 1e-6;
        private const double ShortestLeg = 1e-9;
        private const double SamePoint = 0.01;

        public static HeightProfile Solve(
            PlanCurve plan, double startHeight, IReadOnlyList<RoadCorner> corners,
            IReadOnlyList<RoadHeight> heights, double endHeight, DesignStandard standard) =>
            Solve(PointsOf(plan, startHeight, corners, heights, endHeight), standard);

        /// <returns>距離の順。両端を含む。</returns>
        internal static List<(double Distance, double Height)> PointsOf(
            PlanCurve plan, double startHeight, IReadOnlyList<RoadCorner> corners,
            IReadOnlyList<RoadHeight> heights, double endHeight)
        {
            var points = new List<(double Distance, double Height)> { (0, startHeight) };
            points.AddRange(plan.Corners.Select(
                corner => (corner.MiddleDistance, corners[corner.Index].Position.Y)));
            points.Add((plan.Length, endHeight));
            foreach (RoadHeight height in heights.OrderBy(height => height.Distance))
            {
                int next = points.FindIndex(point => point.Distance >= height.Distance);
                if (next > 0 && points[next].Distance - height.Distance > SamePoint
                    && height.Distance - points[next - 1].Distance > SamePoint)
                {
                    points.Insert(next, (height.Distance, height.Height));
                }
            }

            return points;
        }

        /// <param name="points">距離の順。両端を含む。</param>
        /// <param name="fixedDistances">勾配が変わらなくても外さない点。なければ null。</param>
        internal static HeightProfile Solve(
            List<(double Distance, double Height)> points, DesignStandard standard,
            ISet<double> fixedDistances = null)
        {
            RemoveUnbent(points, fixedDistances);
            return Round(points, standard);
        }

        /// <summary>勾配が変わらない点を外す。残すと、隣の点を丸める長さが足りなくなる。</summary>
        private static void RemoveUnbent(
            List<(double Distance, double Height)> points, ISet<double> fixedDistances)
        {
            for (int i = 1; i < points.Count - 1;)
            {
                double before = points[i].Distance - points[i - 1].Distance;
                double after = points[i + 1].Distance - points[i].Distance;
                bool isUnbent = before > ShortestLeg && after > ShortestLeg
                    && Math.Abs((points[i + 1].Height - points[i].Height) / after
                        - (points[i].Height - points[i - 1].Height) / before) < SameGrade;
                if (isUnbent && fixedDistances?.Contains(points[i].Distance) != true)
                {
                    points.RemoveAt(i);
                }
                else
                {
                    i++;
                }
            }
        }

        private static HeightProfile Round(
            IReadOnlyList<(double Distance, double Height)> points, DesignStandard standard)
        {
            int last = points.Count - 1;
            double[] distances = points.Select(point => point.Distance).ToArray();
            double[] heights = points.Select(point => point.Height).ToArray();
            var legs = new double[last];
            var grades = new double[last];
            for (int i = 0; i < last; i++)
            {
                legs[i] = distances[i + 1] - distances[i];
                grades[i] = legs[i] > ShortestLeg ? (heights[i + 1] - heights[i]) / legs[i] : 0;
            }

            var demands = new LegDemand[last - 1];
            for (int i = 0; i < demands.Length; i++)
            {
                double half = CurveLength(grades[i + 1] - grades[i], standard) / 2;
                demands[i] = new LegDemand(half, half, true);
            }

            LegSharing.Allocate(legs, demands);

            var halfLengths = new double[last + 1];
            for (int i = 0; i < demands.Length; i++)
            {
                halfLengths[i + 1] = demands[i].Before;
            }

            return new HeightProfile(distances, heights, grades, halfLengths);
        }

        private static double CurveLength(double change, DesignStandard standard) =>
            Math.Abs(change) < SameGrade ? 0 : standard.VerticalLength(change);
    }
}
