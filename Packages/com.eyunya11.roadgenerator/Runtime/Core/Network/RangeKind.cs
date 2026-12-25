namespace RoadGenerator.Core
{
    /// <summary>場所ごとに変える内容。</summary>
    public enum RangeKind
    {
        /// <summary>縁石をなくす。</summary>
        NoKerb,

        /// <summary>歩道と縁石をなくす。</summary>
        NoSidewalk,

        /// <summary>中央線を変える。</summary>
        CenterLine,

        /// <summary>車線の境界線を変える。</summary>
        LaneLine,

        /// <summary>外側線を変える。</summary>
        OuterLine,

        /// <summary>地面、高架、トンネルを選ぶ。</summary>
        Form,

        /// <summary>街路樹や街灯を、置くか置かないか。</summary>
        Objects,
    }
}
