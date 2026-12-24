namespace RoadGenerator.Core
{
    /// <summary>線の引き方と色の組。</summary>
    internal readonly struct LineChoice
    {
        public LineChoice(LineStyle style, LineColor color)
        {
            Style = style;
            Color = color;
        }

        public LineStyle Style { get; }

        public LineColor Color { get; }
    }
}
