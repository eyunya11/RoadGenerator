namespace RoadGenerator.Core
{
    /// <summary>道路の、つかめる所。</summary>
    public sealed class RoadGrip
    {
        internal RoadGrip(GripKind kind, int roadId, RoadPointId point, int cornerIndex, Vec3 position)
        {
            Kind = kind;
            RoadId = roadId;
            Point = point;
            CornerIndex = cornerIndex;
            Position = position;
        }

        public GripKind Kind { get; }

        /// <summary>つかんだ道路。何本かが共有する端では、マウスにいちばん近いもの。</summary>
        public int RoadId { get; }

        /// <summary>端か角。カーブと制御点では、その角。まっすぐな所では使わない。</summary>
        public RoadPointId Point { get; }

        /// <summary>角の並びでの番号。まっすぐな所では、角を足す番号。端では使わない。</summary>
        public int CornerIndex { get; }

        public Vec3 Position { get; }
    }
}
