using System;
using System.Collections.Generic;

namespace RoadGenerator.Core
{
    /// <summary>端と角の高さから、道路に沿った高さを決める。</summary>
    public static class ProfileSolver
    {
        private const double SameGrade = 1e-6;
        private const double ShortestLeg = 1e-9;

        public static HeightProfile Solve(
            PlanCurve plan, double startHeight, IReadOnlyList<RoadCorner> corners, double endHeight,
            DesignStandard standard)
        {
            int last = plan.Corners.Count + 1;
            var distances = new double[last + 1];
            var heights = new double[last + 1];
            heights[0] = startHeight;
            distances[last] = plan.Length;
            heights[last] = endHeight;
            for (int i = 1; i < last; i++)
            {
                SolvedCorner corner = plan.Corners[i - 1];
                distances[i] = corner.MiddleDistance;
                heights[i] = corners[corner.Index].Position.Y;
            }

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

        private static double CurveLength(double change, DesignStandard standard)
        {
            if (Math.Abs(change) < SameGrade)
            {
                return 0;
            }

            double radius = change < 0 ? standard.CrestRadius : standard.SagRadius;
            return Math.Max(standard.MinVerticalLength, radius * Math.Abs(change));
        }
    }
}
