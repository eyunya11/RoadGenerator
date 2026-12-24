namespace RoadGenerator.Core
{
    /// <summary>断面を作る帯の種類。</summary>
    public enum BandKind
    {
        /// <summary>車線。</summary>
        Lane,

        /// <summary>路肩。</summary>
        Shoulder,

        /// <summary>中央分離帯。</summary>
        Median,

        /// <summary>歩道。</summary>
        Sidewalk,

        /// <summary>側溝。</summary>
        Gutter,
    }
}
