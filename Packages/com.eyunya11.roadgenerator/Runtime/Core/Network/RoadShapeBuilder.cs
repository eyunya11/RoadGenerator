using System.Collections.Generic;
using System.Linq;

namespace RoadGenerator.Core
{
    /// <summary>道路のデータから、中心線の形と高さを求める。</summary>
    public static class RoadShapeBuilder
    {
        /// <returns>端の点がないか、数値がおかしくて作れないときは null。</returns>
        public static RoadShape Build(RoadNetwork network, Road road, IRoadTypeSource types) =>
            Build(network, road, types, true);

        /// <param name="matchesCrossings">交差点の所で、高さを主の道路に合わせるか。</param>
        internal static RoadShape Build(RoadNetwork network, Road road, IRoadTypeSource types, bool matchesCrossings)
        {
            PlanCurve plan = BuildPlan(network, road, types);
            if (plan == null)
            {
                return null;
            }

            List<(double Distance, double Height)> points = ProfileSolver.PointsOf(
                plan, network.FindNode(road.StartNodeId).Position.Y, road.Corners, road.Heights,
                network.FindNode(road.EndNodeId).Position.Y);
            ISet<double> fixedDistances =
                matchesCrossings ? CrossingHeights.AddTo(points, network, road, types, plan) : null;
            int speed = StandardRoadTypes.OrMissing(types.Find(road.TypeId)).DesignSpeed;
            return new RoadShape(plan, ProfileSolver.Solve(points, DesignStandard.For(speed), fixedDistances));
        }

        /// <returns>作れないときは null。</returns>
        internal static PlanCurve BuildPlan(RoadNetwork network, Road road, IRoadTypeSource types)
        {
            RoadNode start = network.FindNode(road.StartNodeId);
            RoadNode end = network.FindNode(road.EndNodeId);
            if (start == null || end == null || !start.Position.IsFinite || !end.Position.IsFinite
                || !road.Corners.All(corner => corner.IsFinite) || !road.Heights.All(height => height.IsFinite))
            {
                return null;
            }

            RoadType type = StandardRoadTypes.OrMissing(types.Find(road.TypeId));
            SectionLayout layout = SectionLayout.Build(type.SectionFor(RoadForm.Auto), false);
            return PlanSolver.Solve(
                start.Position.Plan, road.Corners, end.Position.Plan, layout.LeftWidth, layout.RightWidth);
        }
    }
}
