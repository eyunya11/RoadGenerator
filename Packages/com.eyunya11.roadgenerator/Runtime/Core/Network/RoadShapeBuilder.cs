using System.Linq;

namespace RoadGenerator.Core
{
    /// <summary>道路のデータから、中心線の形と高さを求める。</summary>
    public static class RoadShapeBuilder
    {
        /// <returns>端の点がないか、数値がおかしくて作れないときは null。</returns>
        public static RoadShape Build(RoadNetwork network, Road road, IRoadTypeSource types)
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
            PlanCurve plan = PlanSolver.Solve(
                start.Position.Plan, road.Corners, end.Position.Plan, layout.LeftWidth, layout.RightWidth);
            HeightProfile heights = ProfileSolver.Solve(
                plan, start.Position.Y, road.Corners, road.Heights, end.Position.Y,
                DesignStandard.For(type.DesignSpeed));
            return new RoadShape(plan, heights);
        }
    }
}
