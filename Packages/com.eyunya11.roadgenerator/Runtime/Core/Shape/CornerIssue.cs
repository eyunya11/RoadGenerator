namespace RoadGenerator.Core
{
    /// <summary>角を、頼まれたとおりに作れなかった理由。</summary>
    public enum CornerIssue
    {
        None,

        /// <summary>道路の幅に合わせて、半径を広げた。</summary>
        Widened,

        /// <summary>直線が足りず、半径を縮めた。</summary>
        Shortened,

        /// <summary>幅に対して急すぎて、内側がとがる。</summary>
        Pinched,
    }
}
