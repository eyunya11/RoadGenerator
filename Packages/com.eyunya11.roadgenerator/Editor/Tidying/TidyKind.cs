namespace RoadGenerator.UnityEditorTools
{
    /// <summary>見本を見てから決める、まとめて整える操作。</summary>
    public enum TidyKind
    {
        /// <summary>坂を整える。</summary>
        Slope,

        /// <summary>まっすぐにする。</summary>
        Straighten,

        /// <summary>2つの端をつなぐ。</summary>
        Connect,

        /// <summary>平行にコピーする。</summary>
        Copy,
    }
}
