namespace RoadGenerator.Core
{
    /// <summary>区間のうち、1本の道路にあたる部分。</summary>
    public sealed class RoadPathPart
    {
        internal RoadPathPart(int roadId, bool isReversed, double start, double end, int startCorner, int endCorner)
        {
            RoadId = roadId;
            IsReversed = isReversed;
            Start = start;
            End = end;
            StartCorner = startCorner;
            EndCorner = endCorner;
        }

        public int RoadId { get; }

        /// <summary>区間の進む向きが、道路の向きと逆か。</summary>
        public bool IsReversed { get; }

        /// <summary>道路の始点から測った距離。向きが逆でも、<see cref="End"/> より小さい。</summary>
        public double Start { get; }

        public double End { get; }

        public double Length => End - Start;

        /// <summary><see cref="Start"/> にある角の番号。道路の端なら -1。</summary>
        internal int StartCorner { get; }

        /// <summary><see cref="End"/> にある角の番号。道路の端なら -1。</summary>
        internal int EndCorner { get; }

        internal bool IsWhole => StartCorner < 0 && EndCorner < 0;
    }
}
