namespace RoadGenerator.Core
{
    /// <summary>断面に引く線。</summary>
    public readonly struct SectionLine
    {
        public SectionLine(LineRole role, double offset, LineStyle style, LineColor color)
        {
            Role = role;
            Offset = offset;
            Style = style;
            Color = color;
        }

        public LineRole Role { get; }

        /// <summary>中心線から左へ測った、線の真ん中の位置。</summary>
        public double Offset { get; }

        /// <summary>実線か破線。</summary>
        public LineStyle Style { get; }

        public LineColor Color { get; }
    }
}
