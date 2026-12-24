using System;
using System.Collections.Generic;
using System.Linq;

namespace RoadGenerator.Core
{
    /// <summary>2つの点の間の道すじを探す。道路の本数が少ないもの、同じなら短いものを選ぶ。</summary>
    internal sealed class RoadPathFinder
    {
        private readonly RoadIndex _index;
        private readonly RoadNetwork _network;

        public RoadPathFinder(RoadIndex index)
        {
            _index = index;
            _network = index.Network;
        }

        /// <returns>道すじがなければ null。</returns>
        public List<RoadPathPart> Between(RoadPointId from, RoadPointId to)
        {
            if (!from.IsNode && !to.IsNode && from.RoadId == to.RoadId)
            {
                return OnOneRoad(from, to);
            }

            // 角から出るときは、その道路の両端のどちらへも進める。
            Dictionary<int, RoadPathPart> starts = ExitsOf(from, true);
            Dictionary<int, RoadPathPart> goals = ExitsOf(to, false);
            var excluded = new HashSet<int> { from.RoadId, to.RoadId };
            ILookup<int, Road> roads = _network.Roads
                .Where(road => !excluded.Contains(road.Id) && road.StartNodeId != road.EndNodeId)
                .SelectMany(road => new[] { (road.StartNodeId, road), (road.EndNodeId, road) })
                .ToLookup(end => end.Item1, end => end.road);

            var waiting = new SortedSet<(int Count, double Length, int NodeId)>();
            var best = new Dictionary<int, (int Count, double Length, int NodeId)>();
            var arrivals = new Dictionary<int, RoadPathPart>();
            foreach (KeyValuePair<int, RoadPathPart> start in starts)
            {
                Reach(start.Key, start.Value, 0, 0);
            }

            (int Count, double Length, int NodeId) goal = (int.MaxValue, 0, 0);
            while (waiting.Count > 0)
            {
                (int count, double length, int nodeId) = waiting.Min;
                waiting.Remove(waiting.Min);
                if (count > goal.Count)
                {
                    break;
                }

                if (goals.TryGetValue(nodeId, out RoadPathPart last))
                {
                    var found = (count + (last == null ? 0 : 1), length + (last?.Length ?? 0), nodeId);
                    goal = found.CompareTo(goal) < 0 ? found : goal;
                }

                foreach (Road road in roads[nodeId])
                {
                    RoadShape shape = _index.Shape(road.Id);
                    if (shape != null)
                    {
                        bool isReversed = road.EndNodeId == nodeId;
                        Reach(
                            isReversed ? road.StartNodeId : road.EndNodeId,
                            new RoadPathPart(road.Id, isReversed, 0, shape.Length, -1, -1), count, length);
                    }
                }
            }

            return goal.NodeId == 0 ? null : Trace();

            void Reach(int nodeId, RoadPathPart part, int count, double length)
            {
                var reached = (count + (part == null ? 0 : 1), length + (part?.Length ?? 0), nodeId);
                if (best.TryGetValue(nodeId, out var known) && known.CompareTo(reached) <= 0)
                {
                    return;
                }

                waiting.Remove(known);
                waiting.Add(reached);
                best[nodeId] = reached;
                arrivals[nodeId] = part;
            }

            List<RoadPathPart> Trace()
            {
                var parts = new List<RoadPathPart>();
                if (goals[goal.NodeId] != null)
                {
                    parts.Add(goals[goal.NodeId]);
                }

                int nodeId = goal.NodeId;
                while (arrivals[nodeId] != null)
                {
                    RoadPathPart part = arrivals[nodeId];
                    parts.Insert(0, part);
                    if (!part.IsWhole)
                    {
                        break;
                    }

                    nodeId = RoadPath.JointBefore(_network, part);
                }

                return parts;
            }
        }

        private List<RoadPathPart> OnOneRoad(RoadPointId from, RoadPointId to)
        {
            int first = Math.Min(from.CornerIndex, to.CornerIndex);
            int second = Math.Max(from.CornerIndex, to.CornerIndex);
            return TryMeasure(from.RoadId, first, out double start) && TryMeasure(from.RoadId, second, out double end)
                ? new List<RoadPathPart> { new RoadPathPart(from.RoadId, false, start, end, first, second) }
                : null;
        }

        /// <summary>点から行ける端と、そこまでの部分。端そのものなら、部分は null。</summary>
        /// <param name="isLeaving">点から端へ進むか。false なら、端から点へ進む。</param>
        private Dictionary<int, RoadPathPart> ExitsOf(RoadPointId point, bool isLeaving)
        {
            var exits = new Dictionary<int, RoadPathPart>();
            if (point.IsNode)
            {
                exits.Add(point.NodeId, null);
            }
            else if (TryMeasure(point.RoadId, point.CornerIndex, out double distance))
            {
                Road road = _network.FindRoad(point.RoadId);
                double length = _index.Shape(road.Id).Length;
                exits[road.StartNodeId] =
                    new RoadPathPart(road.Id, isLeaving, 0, distance, -1, point.CornerIndex);

                // 輪では、始点と終点が同じ点になる。終点側を使う。
                exits[road.EndNodeId] =
                    new RoadPathPart(road.Id, !isLeaving, distance, length, point.CornerIndex, -1);
            }

            return exits;
        }

        private bool TryMeasure(int roadId, int corner, out double distance)
        {
            SolvedCorner solved = _index.Shape(roadId)?.Plan.Corners.FirstOrDefault(item => item.Index == corner);
            distance = solved?.MiddleDistance ?? 0;
            return solved != null;
        }
    }
}
