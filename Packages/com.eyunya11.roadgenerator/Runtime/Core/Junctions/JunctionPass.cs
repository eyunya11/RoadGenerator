namespace RoadGenerator.Core
{
    /// <summary>道路が、ある場所を通る所。</summary>
    internal sealed class JunctionPass
    {
        /// <param name="isEnd">道路の端か。</param>
        /// <param name="distance">始点の端なら0、終点の端なら無限大。</param>
        public JunctionPass(JunctionPlace place, int roadId, bool isEnd, double distance)
        {
            Place = place;
            RoadId = roadId;
            IsEnd = isEnd;
            Distance = distance;
        }

        public JunctionPlace Place { get; set; }

        public int RoadId { get; }

        public bool IsEnd { get; }

        public double Distance { get; }

        /// <summary>同じ道路の、始点の側の隣。なければ null。</summary>
        public JunctionPass Previous { get; set; }

        /// <summary>同じ道路の、終点の側の隣。なければ null。</summary>
        public JunctionPass Next { get; set; }
    }
}
