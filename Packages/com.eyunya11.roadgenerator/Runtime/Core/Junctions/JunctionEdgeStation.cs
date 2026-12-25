namespace RoadGenerator.Core
{
    /// <summary>交差点の縁に沿って、車道の外側の断面を置く1か所。縁が位置0で、左が外。</summary>
    internal sealed class JunctionEdgeStation
    {
        public JunctionEdgeStation(RoadFrame frame, StripProfile before, StripProfile after)
        {
            Frame = frame;
            Before = before;
            After = after;
        }

        public RoadFrame Frame { get; set; }

        /// <summary>手前の面の終わりの断面。始まりの口では、道路の側の断面。手前に面がなければ null。</summary>
        public StripProfile Before { get; set; }

        /// <summary>先の面の始まりの断面。終わりの口では、道路の側の断面。先に面がなければ null。</summary>
        public StripProfile After { get; set; }
    }
}
