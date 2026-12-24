using System;
using System.Collections.Generic;
using System.Linq;

namespace RoadGenerator.Core
{
    /// <summary>設計速度の目安と比べて、外れている所を調べる。</summary>
    public static class RoadChecker
    {
        private const double Tolerance = 1e-6;

        /// <returns>始点に近い順。</returns>
        public static IReadOnlyList<RoadWarning> Check(RoadShape shape, RoadType type)
        {
            DesignStandard standard = DesignStandard.For(StandardRoadTypes.OrMissing(type).DesignSpeed);
            var warnings = new List<RoadWarning>();
            foreach (SolvedCorner corner in shape.Plan.Corners)
            {
                if (corner.Radius < standard.MinRadius - Tolerance)
                {
                    Add(RoadWarningKind.SmallRadius, standard.MinRadius);
                }

                if (corner.IsFolded)
                {
                    warnings.Add(new RoadWarning(
                        RoadWarningKind.Folded, corner.MiddleDistance, Math.Abs(corner.Turn), PlanSolver.SharpestTurn));
                }

                switch (corner.Issue)
                {
                    case CornerIssue.Widened:
                        Add(RoadWarningKind.Widened, corner.RequestedRadius);
                        break;
                    case CornerIssue.Shortened:
                        Add(RoadWarningKind.Shortened, corner.RequestedRadius);
                        break;
                    case CornerIssue.Pinched:
                        Add(RoadWarningKind.Pinched, corner.SmallestRadius);
                        break;
                }

                void Add(RoadWarningKind kind, double limit) =>
                    warnings.Add(new RoadWarning(kind, corner.MiddleDistance, corner.Radius, limit));
            }

            double grade = Math.Abs(shape.Heights.SteepestGrade);
            if (grade > standard.MaxGrade + Tolerance)
            {
                warnings.Add(new RoadWarning(
                    RoadWarningKind.SteepGrade, shape.Heights.SteepestDistance, grade, standard.MaxGrade));
            }

            return warnings.OrderBy(warning => warning.Distance).ToArray();
        }
    }
}
