namespace RoadGenerator.Core
{
    /// <summary>断面を切り分けた1つ分の面。縦の面では、左右の位置が同じになる。</summary>
    public readonly struct SectionStrip
    {
        public SectionStrip(
            SurfaceKind surface, bool isDashed,
            double leftOffset, double leftHeight, double rightOffset, double rightHeight)
        {
            Surface = surface;
            IsDashed = isDashed;
            LeftOffset = leftOffset;
            LeftHeight = leftHeight;
            RightOffset = rightOffset;
            RightHeight = rightHeight;
        }

        public SurfaceKind Surface { get; }

        /// <summary>破線か。塗らない所は、車道と同じ面になる。</summary>
        public bool IsDashed { get; }

        /// <summary>中心線から左へ測った位置。</summary>
        public double LeftOffset { get; }

        public double LeftHeight { get; }

        public double RightOffset { get; }

        public double RightHeight { get; }
    }
}
