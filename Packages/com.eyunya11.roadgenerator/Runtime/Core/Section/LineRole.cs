namespace RoadGenerator.Core
{
    /// <summary>線の役目。</summary>
    public enum LineRole
    {
        /// <summary>中央線。向きが違う車線の間。</summary>
        Center,

        /// <summary>車線の境界線。</summary>
        Lane,

        /// <summary>外側線。車線と路肩の間。</summary>
        Outer,
    }
}
