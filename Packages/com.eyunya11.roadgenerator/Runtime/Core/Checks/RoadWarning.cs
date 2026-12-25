namespace RoadGenerator.Core
{
    /// <summary>基準から外れた所。</summary>
    public readonly struct RoadWarning
    {
        public RoadWarning(RoadWarningKind kind, double distance, double value, double limit)
        {
            Kind = kind;
            Distance = distance;
            Value = value;
            Limit = limit;
        }

        public RoadWarningKind Kind { get; }

        /// <summary>道路の始点から測った距離。交差点の警告では0。</summary>
        public double Distance { get; }

        /// <summary>
        /// 実際の値。半径（m）、勾配、曲がる角度など、<see cref="Kind"/> で決まる。勾配は、下り坂でも正の値にする。
        /// </summary>
        public double Value { get; }

        /// <summary>比べた相手。目安の値、頼まれた半径、内側がとがらない最小の半径、曲げられる最大の角度のどれか。</summary>
        public double Limit { get; }
    }
}
