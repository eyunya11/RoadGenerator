using System.Collections.Generic;
using System.Linq;

namespace RoadGenerator.Core
{
    /// <summary>道路の形が変わったあと、付いている点と、その先の道路を直す。</summary>
    internal sealed class RoadPropagation
    {
        private const double SamePlace = 1e-9;

        private readonly RoadNetwork _network;
        private readonly IRoadTypeSource _types;
        private readonly Dictionary<int, RoadShape> _before = new Dictionary<int, RoadShape>();

        public RoadPropagation(RoadNetwork network, IRoadTypeSource types)
        {
            _network = network;
            _types = types;
        }

        /// <summary>変える前の形を覚える。場所ごとの変更を、同じ場所へ移すために使う。</summary>
        public void Remember(IEnumerable<int> roadIds)
        {
            foreach (int id in roadIds)
            {
                Road road = _network.FindRoad(id);
                if (road.Ranges.Count > 0 && !_before.ContainsKey(id))
                {
                    _before[id] = RoadShapeBuilder.Build(_network, road, _types);
                }
            }
        }

        /// <returns>形が変わった道路。</returns>
        public ISet<int> Run(IEnumerable<int> editedRoadIds)
        {
            var changed = new SortedSet<int>(editedRoadIds);
            var edited = new HashSet<int>(changed);
            SortedSet<int> remaining = FindReachable(changed);
            Remember(remaining.Where(id => !edited.Contains(id)).ToArray());
            while (remaining.Count > 0)
            {
                int id = ChooseNext(remaining, edited);
                remaining.Remove(id);
                if (changed.Contains(id))
                {
                    Update(_network.FindRoad(id), changed);
                }
            }

            return changed;
        }

        private void Update(Road road, ISet<int> changed)
        {
            RoadShape shape = RoadShapeBuilder.Build(_network, road, _types);
            if (shape == null)
            {
                return;
            }

            if (_before.TryGetValue(road.Id, out RoadShape before) && before != null)
            {
                road.Ranges = road.Ranges.Select(new RangeMapper(before, shape).Map).ToList();
            }

            foreach (RoadNode node in _network.Nodes.Where(n => n.OnRoadId == road.Id))
            {
                Vec3 position = shape.PlaceOn(node, node.Position.Plan);
                if ((position - node.Position).Length > SamePlace)
                {
                    node.Position = position;
                    changed.UnionWith(_network.Roads.Where(r => r.Uses(node.Id)).Select(r => r.Id));
                }
            }
        }

        /// <summary>付いている点をたどって、影響が届くかもしれない道路を集める。</summary>
        private SortedSet<int> FindReachable(IEnumerable<int> start)
        {
            var found = new SortedSet<int>(start);
            var queue = new Queue<int>(found);
            while (queue.Count > 0)
            {
                int host = queue.Dequeue();
                var nodes = new HashSet<int>(_network.Nodes.Where(n => n.OnRoadId == host).Select(n => n.Id));
                if (nodes.Count == 0)
                {
                    continue;
                }

                foreach (Road road in _network.Roads)
                {
                    if ((nodes.Contains(road.StartNodeId) || nodes.Contains(road.EndNodeId)) && found.Add(road.Id))
                    {
                        queue.Enqueue(road.Id);
                    }
                }
            }

            return found;
        }

        /// <summary>付いている相手がまだ残っている道路は後に回す。互いに付き合っていたら、編集した道路から直す。</summary>
        private int ChooseNext(SortedSet<int> remaining, HashSet<int> edited)
        {
            foreach (int id in remaining)
            {
                Road road = _network.FindRoad(id);
                if (!Waits(road.StartNodeId, id) && !Waits(road.EndNodeId, id))
                {
                    return id;
                }
            }

            int first = remaining.FirstOrDefault(edited.Contains);
            return first != 0 ? first : remaining.Min;

            bool Waits(int nodeId, int id)
            {
                int host = _network.FindNode(nodeId)?.OnRoadId ?? 0;
                return host != id && remaining.Contains(host);
            }
        }
    }
}
