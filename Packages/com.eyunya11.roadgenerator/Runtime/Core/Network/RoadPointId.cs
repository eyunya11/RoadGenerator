using System;

namespace RoadGenerator.Core
{
    /// <summary>道路の端か角を指す番号。端は、何本の道路が共有していても1つの点とする。</summary>
    public readonly struct RoadPointId : IEquatable<RoadPointId>
    {
        private RoadPointId(int nodeId, int roadId, int cornerIndex)
        {
            NodeId = nodeId;
            RoadId = roadId;
            CornerIndex = cornerIndex;
        }

        /// <summary>端の点。角なら0。</summary>
        public int NodeId { get; }

        /// <summary>角のある道路。端なら0。</summary>
        public int RoadId { get; }

        /// <summary>角の並びでの番号。端なら0。</summary>
        public int CornerIndex { get; }

        public bool IsNode => NodeId != 0;

        public static RoadPointId Node(int nodeId) => new RoadPointId(nodeId, 0, 0);

        public static RoadPointId Corner(int roadId, int index) => new RoadPointId(0, roadId, index);

        public bool Equals(RoadPointId other) =>
            NodeId == other.NodeId && RoadId == other.RoadId && CornerIndex == other.CornerIndex;

        public override bool Equals(object obj) => obj is RoadPointId other && Equals(other);

        public override int GetHashCode() => HashCode.Combine(NodeId, RoadId, CornerIndex);

        public override string ToString() => IsNode ? $"端 {NodeId}" : $"道路 {RoadId} の角 {CornerIndex}";
    }
}
