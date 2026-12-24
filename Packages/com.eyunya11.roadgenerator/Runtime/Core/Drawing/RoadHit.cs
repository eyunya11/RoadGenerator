namespace RoadGenerator.Core
{
    /// <summary>光線が当たった道路の場所。</summary>
    public readonly struct RoadHit
    {
        public RoadHit(int roadId, double distance, Vec3 position, double rayDistance)
        {
            RoadId = roadId;
            Distance = distance;
            Position = position;
            RayDistance = rayDistance;
        }

        public int RoadId { get; }

        /// <summary>道路の始点から、中心線に沿って測った距離。</summary>
        public double Distance { get; }

        /// <summary>中心線の上の位置。</summary>
        public Vec3 Position { get; }

        /// <summary>光線の始点から、当たった路面までの距離。</summary>
        public double RayDistance { get; }
    }
}
