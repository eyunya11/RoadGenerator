namespace RoadGenerator.Core
{
    /// <summary>交差点から出ていく道路1本分。</summary>
    public sealed class JunctionMouth
    {
        internal JunctionMouth(int roadId, int placeId, bool leavesForward, double distance, bool isMain)
        {
            RoadId = roadId;
            PlaceId = placeId;
            LeavesForward = leavesForward;
            Distance = distance;
            IsMain = isMain;
        }

        public int RoadId { get; }

        /// <summary>この口がある、点か交わりの番号。</summary>
        public int PlaceId { get; }

        /// <summary>道路の終点へ向かって出ていくか。</summary>
        public bool LeavesForward { get; }

        /// <summary>道路のメッシュを切る距離。</summary>
        public double Distance { get; }

        /// <summary>主の道路の口か。</summary>
        public bool IsMain { get; }
    }
}
