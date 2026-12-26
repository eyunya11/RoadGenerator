namespace RoadGenerator.Core
{
    /// <summary>信号の色。</summary>
    public enum SignalLight
    {
        /// <summary>消えているか、信号がない。</summary>
        Off,

        Green,
        Yellow,
        Red,

        /// <summary>歩行者用の、青の点滅。</summary>
        FlashingGreen,

        FlashingYellow,
        FlashingRed,
    }
}
