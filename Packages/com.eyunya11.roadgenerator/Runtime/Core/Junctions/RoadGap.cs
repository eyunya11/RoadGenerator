namespace RoadGenerator.Core
{
    /// <summary>交差点に入るので、道路のメッシュを作らない区間。道路の始点から測る。</summary>
    public readonly struct RoadGap
    {
        public RoadGap(double start, double end)
        {
            Start = start;
            End = end;
        }

        public double Start { get; }

        public double End { get; }
    }
}
