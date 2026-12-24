namespace RoadGenerator.Core
{
    /// <summary>坂の形。</summary>
    public enum SlopeKind
    {
        /// <summary>一定の勾配。</summary>
        Even,

        /// <summary>両端の勾配を0にする。</summary>
        EaseEnds,

        /// <summary>真ん中を上げる。下げればくぼむ。</summary>
        Hill,

        /// <summary>両端の勾配を、隣の道路に合わせる。</summary>
        MatchNeighbours,
    }
}
