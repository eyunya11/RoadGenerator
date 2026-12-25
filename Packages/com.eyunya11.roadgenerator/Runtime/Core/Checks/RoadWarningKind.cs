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

        /// <summary>交差点に集まる道路が多すぎる。値は口の数。</summary>
        ManyMouths,

        /// <summary>交差点で隣り合う道路の角度が、目安より小さい。値は角度（ラジアン）。</summary>
        SharpCrossing,

        /// <summary>角度が小さすぎて、交差点にしなかった。</summary>
        TooSharpCrossing,

        /// <summary>交差点のすぐ外の勾配が、目安より急。</summary>
        SteepJunction,

        /// <summary>立体交差で、上の道路の下面と、下の路面の間が狭い。値は間の高さ（m）。</summary>
        LowClearance,

        /// <summary>道路が短く、交差点の角に決まりの長さが入らなかった。</summary>
        ShortCorner,

        /// <summary>交わる所で、2本の道路の高さが合わなかった。値は高さの差（m）。</summary>
        HeightMismatch,

        /// <summary>道路が短く、横断歩道か停止線か「止まれ」の文字が入らない。</summary>
        NoRoomForEquipment,

        /// <summary>途中の横断歩道が、交差点か道路の端に近く、描けない。</summary>
        HiddenCrosswalk,
    }
}
