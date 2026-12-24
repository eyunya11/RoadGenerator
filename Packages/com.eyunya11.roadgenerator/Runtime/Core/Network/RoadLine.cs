using System.Collections.Generic;

namespace RoadGenerator.Core
{
    /// <summary>道路の、端を除いた形。角と高さの点。</summary>
    public sealed class RoadLine
    {
        public RoadLine(IReadOnlyList<RoadCorner> corners, IReadOnlyList<RoadHeight> heights)
        {
            Corners = corners;
            Heights = heights;
        }

        public IReadOnlyList<RoadCorner> Corners { get; }

        public IReadOnlyList<RoadHeight> Heights { get; }
    }
}
