namespace RoadGenerator.Core
{
    /// <summary>道路のどこをつかんだか。</summary>
    public enum GripKind
    {
        /// <summary>道路の端。</summary>
        End,

        /// <summary>道路の途中の角。</summary>
        Corner,

        /// <summary>まっすぐな所。動かすと、角が増える。</summary>
        Line,

        /// <summary>カーブ。動かすと、半径が変わる。</summary>
        Curve,

        /// <summary>細かく直している角の、カーブの始まり。</summary>
        FreeStart,

        /// <summary>細かく直している角の、始まり側の制御点。</summary>
        FreeStartHandle,

        /// <summary>細かく直している角の、終わり側の制御点。</summary>
        FreeEndHandle,

        /// <summary>細かく直している角の、カーブの終わり。</summary>
        FreeEnd,
    }
}
