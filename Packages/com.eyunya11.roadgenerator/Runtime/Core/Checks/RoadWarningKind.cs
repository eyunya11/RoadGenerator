namespace RoadGenerator.Core
{
    /// <summary>警告の種類。どれも、道路は作ったうえで知らせる。</summary>
    public enum RoadWarningKind
    {
        /// <summary>半径が、設計速度の目安より小さい。</summary>
        SmallRadius,

        /// <summary>勾配が、設計速度の目安より急。</summary>
        SteepGrade,

        /// <summary>道路の幅に合わせて、頼まれた半径より広げた。</summary>
        Widened,

        /// <summary>直線が足りず、頼まれた形より縮めた。</summary>
        Shortened,

        /// <summary>幅に対して急すぎて、内側がとがっている。</summary>
        Pinched,

        /// <summary>ほぼ真後ろへ折り返している。値は曲がる角度（ラジアン）。</summary>
        Folded,
    }
}
