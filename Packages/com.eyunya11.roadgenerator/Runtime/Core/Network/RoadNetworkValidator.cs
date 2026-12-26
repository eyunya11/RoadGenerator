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

            IEnumerable<int> ids = network.Nodes.Select(node => node.Id).Concat(network.Roads.Select(road => road.Id))
                .Concat(network.Crossings.Select(crossing => crossing.Id))
                .Concat(network.Crosswalks.Select(crosswalk => crosswalk.Id));
            foreach (int id in ids.GroupBy(id => id).Where(same => same.Count() > 1).Select(same => same.Key))
            {
                problems.Add(new NetworkProblem(
                    NetworkProblemKind.DuplicateId,
                    network.FindRoad(id) == null ? 0 : id,
                    network.FindNode(id) == null ? 0 : id,
                    network.FindCrossing(id) == null ? 0 : id,
                    network.FindCrosswalk(id) == null ? 0 : id));
            }

            foreach (RoadNode node in network.Nodes)
            {
                if (node.OnRoadId != 0 && network.FindRoad(node.OnRoadId) == null)
                {
                    problems.Add(new NetworkProblem(NetworkProblemKind.MissingHostRoad, 0, node.Id));
                }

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
                    + road.Heights.Count(height => !height.IsFinite)
                    + road.Ranges.Count(range => !Vec3.IsNumber(range.Start) || !Vec3.IsNumber(range.End));
                for (int i = 0; i < broken; i++)
                {
                    problems.Add(new NetworkProblem(NetworkProblemKind.InvalidNumber, road.Id, 0));
                }
            }

            foreach (RoadCrossing crossing in network.Crossings)
            {
                NetworkProblemKind? kind = CheckCrossing(network, crossing, types);
                if (kind != null)
                {
                    problems.Add(new NetworkProblem(kind.Value, 0, 0, crossing.Id));
                }
            }

            foreach (RoadCrosswalk crosswalk in network.Crosswalks)
            {
                NetworkProblemKind? kind = CheckCrosswalk(network, crosswalk, types);
                if (kind != null)
                {
                    problems.Add(new NetworkProblem(kind.Value, 0, 0, 0, crosswalk.Id));
                }
            }

            foreach (int placeId in network.JunctionEdits.SelectMany(edit => edit.PlaceIds)
                .Where(id => !network.HasPlace(id)))
            {
                problems.Add(new NetworkProblem(NetworkProblemKind.MissingJunctionPlace, 0, 0, placeId));
            }

            foreach (JunctionEdit edit in network.JunctionEdits.Where(edit => edit.Signal.Check() != EditError.None))
            {
                problems.Add(new NetworkProblem(
                    NetworkProblemKind.InvalidNumber, 0, 0, edit.PlaceIds.DefaultIfEmpty().First()));
            }

            return problems;
        }

        private static NetworkProblemKind? CheckCrosswalk(
            RoadNetwork network, RoadCrosswalk crosswalk, IRoadTypeSource types)
        {
            Road road = network.FindRoad(crosswalk.RoadId);
            return !Vec3.IsNumber(crosswalk.Distance) ? NetworkProblemKind.InvalidNumber
                : road == null ? NetworkProblemKind.MissingCrosswalkRoad
                : IsOn(network, road, crosswalk.Distance, types) ? (NetworkProblemKind?)null
                : NetworkProblemKind.CrosswalkOffRoad;
        }

        private static NetworkProblemKind? CheckCrossing(
            RoadNetwork network, RoadCrossing crossing, IRoadTypeSource types)
        {
            Road first = network.FindRoad(crossing.FirstRoadId);
            Road second = network.FindRoad(crossing.SecondRoadId);
            if (!crossing.IsFinite)
            {
                return NetworkProblemKind.InvalidNumber;
            }

            if (first == null || second == null)
            {
                return NetworkProblemKind.MissingCrossingRoad;
            }

            return IsOn(network, first, crossing.FirstDistance, types)
                && IsOn(network, second, crossing.SecondDistance, types)
                ? (NetworkProblemKind?)null
                : NetworkProblemKind.CrossingOffRoad;
        }

        /// <summary>形を作れない道路の問題は、道路のほうで知らせる。</summary>
        private static bool IsOn(RoadNetwork network, Road road, double distance, IRoadTypeSource types)
        {
            RoadShape shape = RoadShapeBuilder.Build(network, road, types);
            return shape == null || (distance >= 0 && distance <= shape.Length);
        }
    }
}
