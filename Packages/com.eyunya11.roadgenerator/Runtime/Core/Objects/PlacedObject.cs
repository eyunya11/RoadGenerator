namespace RoadGenerator.Core
{
    /// <summary>道路に沿って並べた物の1つ。</summary>
    public readonly struct PlacedObject
    {
        internal PlacedObject(RoadObjectKind kind, RoadSide side, double distance, Vec3 position, Vec2 toRoad)
        {
            Kind = kind;
            Side = side;
            Distance = distance;
            Position = position;
            ToRoad = toRoad;
        }

        public RoadObjectKind Kind { get; }

        /// <summary>左か右。</summary>
        public RoadSide Side { get; }

        /// <summary>道路の始点からの距離。</summary>
        public double Distance { get; }

        /// <summary>道路網から見た、根元の位置。</summary>
        public Vec3 Position { get; }

        /// <summary>上から見た、車道への向き。長さは1。</summary>
        public Vec2 ToRoad { get; }
    }
}
