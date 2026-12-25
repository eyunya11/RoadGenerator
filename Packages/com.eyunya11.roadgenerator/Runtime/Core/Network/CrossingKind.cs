namespace RoadGenerator.Core
{
    /// <summary>2本の道路の交わり方。</summary>
    public enum CrossingKind
    {
        /// <summary>同じ高さで交わる。</summary>
        Junction,

        /// <summary>高さが違い、上と下を通る。</summary>
        Separate,

        /// <summary>角度が小さすぎて、交差点にできない。</summary>
        TooSharp,
    }
}
