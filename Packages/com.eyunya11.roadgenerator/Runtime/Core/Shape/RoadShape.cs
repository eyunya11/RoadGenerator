namespace RoadGenerator.Core
{
    /// <summary>1本の道路の、中心線の形と高さ。</summary>
    public sealed class RoadShape
    {
        public RoadShape(PlanCurve plan, HeightProfile heights)
        {
            Plan = plan;
            Heights = heights;
        }

        public PlanCurve Plan { get; }

        public HeightProfile Heights { get; }

        /// <summary>上から見た長さ。道路に沿った距離は、すべてこの長さで測る。</summary>
        public double Length => Plan.Length;

        public RoadPoint PointAt(double distance) =>
            new RoadPoint(Plan.PointAt(distance), Heights.HeightAt(distance), Heights.GradeAt(distance));

        /// <summary>付いている点の距離を、いちばん近い所に直す。</summary>
        /// <returns>点を置く位置。</returns>
        internal Vec3 PlaceOn(RoadNode node, Vec2 position)
        {
            node.OnRoadDistance = Plan.Nearest(position).Distance;
            return PointAt(node.OnRoadDistance).Position;
        }
    }
}
