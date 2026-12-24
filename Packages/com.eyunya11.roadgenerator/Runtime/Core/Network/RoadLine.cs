using System.Collections.Generic;

namespace RoadGenerator.Core
{
    /// <summary>道路の、端を除いた形。角と高さの点。</summary>
    public sealed class RoadLine
    {
        /// <param name="heights">null なら、今の高さの点を残し、形が変わった分だけ動かす。</param>
        public RoadLine(IReadOnlyList<RoadCorner> corners, IReadOnlyList<RoadHeight> heights)
        {
            Corners = corners;
            Heights = heights;
        }

        public IReadOnlyList<RoadCorner> Corners { get; }

        /// <summary>今の高さの点を残すなら null。</summary>
        public IReadOnlyList<RoadHeight> Heights { get; }
    }
}
