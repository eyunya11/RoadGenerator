using System;
using System.Collections.Generic;
using System.Linq;

namespace RoadGenerator.Core
{
    /// <summary>道路1本。</summary>
    [Serializable]
    public class Road
    {
        public int Id;
        public int StartNodeId;
        public int EndNodeId;
        public string TypeId = "";
        public List<RoadCorner> Corners = new List<RoadCorner>();

        /// <summary>途中の高さ。並び順は問わない。</summary>
        public List<RoadHeight> Heights = new List<RoadHeight>();

        /// <summary>場所ごとの変更。後ろのものほど優先する。</summary>
        public List<RoadRange> Ranges = new List<RoadRange>();

        /// <summary>当たり判定を付けるか。</summary>
        public bool HasCollider = true;

        public Road Clone()
        {
            var copy = (Road)MemberwiseClone();
            copy.Corners = Corners.Select(corner => corner.Clone()).ToList();
            copy.Heights = Heights.Select(height => height.Clone()).ToList();
            copy.Ranges = Ranges.Select(range => range.Clone()).ToList();
            return copy;
        }

        internal bool Uses(int nodeId) => StartNodeId == nodeId || EndNodeId == nodeId;
    }
}
