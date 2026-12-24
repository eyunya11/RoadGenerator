namespace RoadGenerator.Core
{
    /// <summary>ある位置からいちばん近い、中心線の上の点。</summary>
    public readonly struct PlanNearest
    {
        public PlanNearest(double distance, Vec2 position, double gap)
        {
            Distance = distance;
            Position = position;
            Gap = gap;
        }

        /// <summary>道路の始点から、中心線に沿って測った距離。</summary>
        public double Distance { get; }

        public Vec2 Position { get; }

        /// <summary>元の位置との離れ。</summary>
        public double Gap { get; }
    }
}
