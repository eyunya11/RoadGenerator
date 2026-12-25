namespace RoadGenerator.Core
{
    /// <summary>道路網の問題の1つ分。</summary>
    public readonly struct NetworkProblem
    {
        public NetworkProblem(NetworkProblemKind kind, int roadId, int nodeId, int crossingId = 0, int crosswalkId = 0)
        {
            Kind = kind;
            RoadId = roadId;
            NodeId = nodeId;
            CrossingId = crossingId;
            CrosswalkId = crosswalkId;
        }

        public NetworkProblemKind Kind { get; }

        /// <summary>問題のある道路。道路の問題でなければ0。</summary>
        public int RoadId { get; }

        /// <summary>問題のある点。点の問題でなければ0。</summary>
        public int NodeId { get; }

        /// <summary>問題のある交わり。交わりの問題でなければ0。</summary>
        public int CrossingId { get; }

        /// <summary>問題のある横断歩道。横断歩道の問題でなければ0。</summary>
        public int CrosswalkId { get; }
    }
}
