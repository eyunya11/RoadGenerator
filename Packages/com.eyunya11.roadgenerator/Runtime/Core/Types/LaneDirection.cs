namespace RoadGenerator.Core
{
    /// <summary>車線の進む向き。</summary>
    public enum LaneDirection
    {
        /// <summary>始点から終点へ。</summary>
        Forward,

        /// <summary>終点から始点へ。</summary>
        Backward,

        /// <summary>両方向。</summary>
        Both,
    }
}
