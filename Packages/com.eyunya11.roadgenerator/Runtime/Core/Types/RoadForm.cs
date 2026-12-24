namespace RoadGenerator.Core
{
    /// <summary>道路が通る場所の形。</summary>
    public enum RoadForm
    {
        /// <summary>高さに合わせて自動で決める。</summary>
        Auto,

        /// <summary>地面。</summary>
        Ground,

        /// <summary>高架。</summary>
        Bridge,

        /// <summary>トンネル。</summary>
        Tunnel,
    }
}
