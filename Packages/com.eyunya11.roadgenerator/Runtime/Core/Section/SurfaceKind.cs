namespace RoadGenerator.Core
{
    /// <summary>面の種類。材質を分けるのに使う。</summary>
    public enum SurfaceKind
    {
        /// <summary>車道と路肩。</summary>
        Asphalt,

        /// <summary>白い線。</summary>
        WhiteLine,

        /// <summary>オレンジの線。</summary>
        OrangeLine,

        /// <summary>縁石。</summary>
        Kerb,

        /// <summary>歩道。</summary>
        Sidewalk,

        /// <summary>中央分離帯。</summary>
        Median,

        /// <summary>側溝。</summary>
        Gutter,

        /// <summary>道路の外側の側面と、端の面。</summary>
        Side,
    }
}
