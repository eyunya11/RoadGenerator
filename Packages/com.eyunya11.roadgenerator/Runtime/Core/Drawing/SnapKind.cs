namespace RoadGenerator.Core
{
    /// <summary>何に吸い付いたか。</summary>
    public enum SnapKind
    {
        None,

        /// <summary>道路の端。</summary>
        RoadEnd,

        /// <summary>道路の途中。</summary>
        RoadMiddle,

        /// <summary>前の点から、道路に直角に当たる所。</summary>
        RoadSquare,

        /// <summary>前の区間をまっすぐ延ばした線。</summary>
        Straight,

        /// <summary>前の区間に直角な線。</summary>
        Square,

        /// <summary>前の区間から45度の線。</summary>
        Diagonal,

        /// <summary>近くの道路に平行な線。</summary>
        Parallel,

        /// <summary>近くの道路に直角な線。</summary>
        ParallelSquare,

        /// <summary>道路を、端からまっすぐ延ばした線。</summary>
        Extension,

        /// <summary>前の区間と同じ長さ。</summary>
        SameLength,

        AxisX,
        AxisZ,

        /// <summary>つかんで動かす前の向き。</summary>
        Original,
    }
}
