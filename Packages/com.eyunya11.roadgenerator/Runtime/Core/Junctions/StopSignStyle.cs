namespace RoadGenerator.Core
{
    /// <summary>「止まれ」の標識に、どちらの板を使うか。</summary>
    public enum StopSignStyle
    {
        /// <summary>交差点ごとに、2種類のどちらか。</summary>
        Mixed,

        /// <summary>「止まれ」だけ。</summary>
        Japanese,

        /// <summary>「止まれ」の下に「STOP」が入ったもの。2017年7月からある。</summary>
        English,
    }
}
