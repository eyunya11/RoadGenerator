namespace RoadGenerator.Core
{
    /// <summary>上から見た中心線の上の1点。</summary>
    public readonly struct PlanPoint
    {
        public PlanPoint(Vec2 position, Vec2 direction, double curvature)
        {
            Position = position;
            Direction = direction;
            Curvature = curvature;
        }

        public Vec2 Position { get; }

        /// <summary>進む向き。長さは1。</summary>
        public Vec2 Direction { get; }

        /// <summary>曲がり方（半径の逆数）。左へ曲がるとき正。</summary>
        public double Curvature { get; }

        /// <summary>左へずらした位置。右へは負の値を渡す。</summary>
        public Vec2 Offset(double left) => Position + Direction.Left() * left;
    }
}
