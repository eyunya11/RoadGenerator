namespace RoadGenerator.Core
{
    /// <summary>信号機の新旧。</summary>
    public enum SignalAge
    {
        /// <summary>交差点では、道路網の設定に従う。道路網の設定では、新旧を混ぜる。</summary>
        Auto,

        /// <summary>薄いLEDのもの。</summary>
        New,

        /// <summary>厚い箱と長いひさしの、電球のもの。</summary>
        Old,
    }
}
