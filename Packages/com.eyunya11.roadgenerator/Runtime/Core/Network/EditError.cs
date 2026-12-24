namespace RoadGenerator.Core
{
    /// <summary>編集を断った理由。</summary>
    public enum EditError
    {
        None,

        /// <summary>数値でない値か、無限大がある。</summary>
        NotFinite,

        /// <summary>道路が短すぎる。</summary>
        TooShort,

        /// <summary>道路、点、角が見つからない。</summary>
        NotFound,

        /// <summary>道路の種類が見つからない。</summary>
        UnknownType,
    }
}
