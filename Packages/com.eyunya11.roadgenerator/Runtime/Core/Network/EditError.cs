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

        /// <summary>選んだものが、ひと続きの区間にならない。</summary>
        NoPath,

        /// <summary>区間の中に、道路の途中に付いた端がある。その端の位置と高さは、相手の道路で決まる。</summary>
        AttachedEnd,

        /// <summary>ほぼ真後ろへ折り返すことになり、カーブを作れない。</summary>
        TooSharp,

        /// <summary>道路の端、交差点、ほかの横断歩道に近すぎる。</summary>
        NoRoom,

        /// <summary>信号に使えない秒数か時刻がある。</summary>
        OutOfRange,
    }
}
