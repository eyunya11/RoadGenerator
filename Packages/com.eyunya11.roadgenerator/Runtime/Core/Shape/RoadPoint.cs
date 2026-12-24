namespace RoadGenerator.Core
{
    /// <summary>道路の中心線の上の1点。</summary>
    public readonly struct RoadPoint
    {
        public RoadPoint(PlanPoint plan, double height, double grade)
        {
            Position = new Vec3(plan.Position, height);
            Direction = plan.Direction;
            Curvature = plan.Curvature;
            Grade = grade;
        }

        public Vec3 Position { get; }

        /// <summary>上から見た、進む向き。長さは1。</summary>
        public Vec2 Direction { get; }

        /// <summary>曲がり方（半径の逆数）。左へ曲がるとき正。</summary>
        public double Curvature { get; }

        /// <summary>勾配。上り坂が正。</summary>
        public double Grade { get; }
    }
}
