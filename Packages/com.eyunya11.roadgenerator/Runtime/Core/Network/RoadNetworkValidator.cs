using System.Collections.Generic;
using System.Linq;

namespace RoadGenerator.Core
{
    /// <summary>読み込んだ道路網に、問題がないかを調べる。書き換えはしない。</summary>
    public static class RoadNetworkValidator
    {
        public static IReadOnlyList<NetworkProblem> Validate(RoadNetwork network, IRoadTypeSource types)
        {
            var problems = new List<NetworkProblem>();
            if (network.Version > RoadNetwork.CurrentVersion)
            {
                problems.Add(new NetworkProblem(NetworkProblemKind.NewerVersion, 0, 0));
            }

            foreach (RoadNode node in network.Nodes)
            {
                if (!node.Position.IsFinite || !Vec3.IsNumber(node.OnRoadDistance))
                {
                    problems.Add(new NetworkProblem(NetworkProblemKind.InvalidNumber, 0, node.Id));
                }
            }

            foreach (Road road in network.Roads)
            {
                foreach (int nodeId in new[] { road.StartNodeId, road.EndNodeId }.Distinct())
                {
                    if (network.FindNode(nodeId) == null)
                    {
                        problems.Add(new NetworkProblem(NetworkProblemKind.MissingNode, road.Id, nodeId));
                    }
                }

                RoadType type = types.Find(road.TypeId);
                if (type == null || !type.IsValid)
                {
                    problems.Add(new NetworkProblem(NetworkProblemKind.MissingType, road.Id, 0));
                }

                int broken = road.Corners.Count(corner => !corner.IsFinite)
                    + road.Ranges.Count(range => !Vec3.IsNumber(range.Start) || !Vec3.IsNumber(range.End));
                for (int i = 0; i < broken; i++)
                {
                    problems.Add(new NetworkProblem(NetworkProblemKind.InvalidNumber, road.Id, 0));
                }
            }

            return problems;
        }
    }
}
