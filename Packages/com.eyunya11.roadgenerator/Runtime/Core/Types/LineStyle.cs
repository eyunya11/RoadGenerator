namespace RoadGenerator.Core
{
    /// <summary>線の引き方。</summary>
    public enum LineStyle
    {
        /// <summary>日本の決まりに合わせて自動で決める。</summary>
        Auto,

        /// <summary>引かない。</summary>
        None,

        /// <summary>実線。</summary>
        Solid,

        /// <summary>破線。</summary>
        Dashed,
    }
}
