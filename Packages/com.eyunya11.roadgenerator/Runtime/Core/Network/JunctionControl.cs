namespace RoadGenerator.Core
{
    /// <summary>交差点の、優先の決め方。</summary>
    public enum JunctionControl
    {
        /// <summary>交わる道路の中央線と歩道から決める。</summary>
        Auto,

        Signal,

        /// <summary>主でない側が止まる。</summary>
        Stop,

        None,
    }
}
