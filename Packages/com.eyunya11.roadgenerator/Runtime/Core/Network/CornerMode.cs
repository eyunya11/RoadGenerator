namespace RoadGenerator.Core
{
    /// <summary>角の丸め方。</summary>
    public enum CornerMode
    {
        /// <summary>入るいちばん大きい半径にする。</summary>
        Largest,

        /// <summary>決めた半径にする。</summary>
        Fixed,

        /// <summary>制御点で細かく決める。</summary>
        Free,
    }
}
