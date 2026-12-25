using System.Collections.Generic;
using System.Linq;

namespace RoadGenerator.Core
{
    /// <summary>道路の形が変わったあと、付いている点と、その先の道路を直す。</summary>
    internal sealed class RoadPropagation
    {
        private const double SamePlace = 1e-9;
        private const double SamePoint = 0.01;
        private const int SelfPasses = 40;
        private const int FreePasses = 4;

        private readonly RoadNetwork _network;
        private readonly IRoadTypeSource _types;
        private readonly Dictionary<int, OldRoad> _before = new Dictionary<int, OldRoad>();

        public RoadPropagation(RoadNetwork network, IRoadTypeSource types)
        {
            _network = network;
            _types = types;
        }

        /// <summary>変える前の形を覚える。場所ごとの変更、高さの点、横断歩道、付いている点を、同じ場所へ移すために使う。</summary>
        /// <param name="movesHeights">高さの点も移すか。編集で決めた高さをそのまま使うときは false。</param>
        /// <param name="oldTypes">変える前の種類。今の種類と同じなら null。</param>
        public void Remember(IEnumerable<int> roadIds, bool movesHeights = true, IRoadTypeSource oldTypes = null)
        {
            foreach (int id in roadIds)
            {
                Road road = _network.FindRoad(id);
                bool isNeeded = road.Ranges.Count > 0 || (movesHeights && road.Heights.Count > 0)
                    || _network.Nodes.Any(node => node.OnRoadId == id)
                    || _network.Crosswalks.Any(crosswalk => crosswalk.RoadId == id);
                if (isNeeded && !_before.ContainsKey(id))
                {
                    RoadShape shape = RoadShapeBuilder.Build(_network, road, oldTypes ?? _types);
                    _before[id] = shape == null ? null : new OldRoad(_network, road, shape, movesHeights);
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
            _before.TryGetValue(road.Id, out OldRoad before);
            RoadShape shape = PlaceOwnEnds(road, before, changed);
            if (shape == null)
            {
                return;
            }

            DistanceMapper mapper = before?.MapTo(shape);
            if (mapper != null)
            {
                road.Ranges = road.Ranges.Select(mapper.Map).ToList();
                foreach (RoadCrosswalk crosswalk in _network.Crosswalks.Where(c => c.RoadId == road.Id))
                {
                    crosswalk.Distance = mapper.Map(crosswalk.Distance);
                }
            }

            foreach (RoadNode node in _network.Nodes.Where(n => n.OnRoadId == road.Id && !road.Uses(n.Id)))
            {
                if (Place(node, road, shape, mapper))
                {
                    AddRoadsAt(node, changed);
                }
            }
        }

        private void AddRoadsAt(RoadNode node, ISet<int> changed) =>
            changed.UnionWith(_network.Roads.Where(road => road.Uses(node.Id)).Select(road => road.Id));

        /// <summary>自分自身の途中に付いている端を置く。端が動くと形も変わるので、落ち着くまで繰り返す。</summary>
        /// <returns>最後の形。</returns>
        private RoadShape PlaceOwnEnds(Road road, OldRoad before, ISet<int> changed)
        {
            RoadNode[] nodes = _network.Nodes.Where(n => n.OnRoadId == road.Id && road.Uses(n.Id)).ToArray();
            RoadShape shape = Rebuild(road, before);
            DistanceMapper mapper = before?.MapTo(shape);
            for (int pass = 0; pass < SelfPasses && shape != null && nodes.Length > 0; pass++)
            {
                bool isSettled = true;
                foreach (RoadNode node in nodes)
                {
                    Vec3 old = node.Position;
                    if (Place(node, road, shape, mapper))
                    {
                        isSettled = false;
                        AddRoadsAt(node, changed);

                        // 2つの場所を行き来するときは、間を取って落ち着かせる。
                        node.Position = pass < FreePasses ? node.Position : Middle(old, node.Position);
                    }
                }

                if (isSettled)
                {
                    break;
                }

                shape = Rebuild(road, before);
                mapper = null;
            }

            foreach (RoadNode node in nodes)
            {
                ReleaseIfOff(node, road, shape);
            }

            return shape;
        }

        /// <summary>高さの点を移してから、形を作る。</summary>
        private RoadShape Rebuild(Road road, OldRoad before)
        {
            RoadShape shape = RoadShapeBuilder.Build(_network, road, _types);
            if (shape == null || before == null || before.Heights.Count == 0)
            {
                return shape;
            }

            // 端が落ち着くまで何度も作り直すので、毎回、変える前の高さから求める。
            DistanceMapper mapper = before.MapTo(shape);
            road.Heights = before.Heights.Select(mapper.Map).ToList();
            var line = new HeightLine(_network, road, shape.Plan);
            if (road.Corners.Count == before.CornerCount && line.Count == before.Line.Count)
            {
                // 端と角の高さが変わった分だけを分ける。横に動いて長さが変わっただけなら、高さは変えない。
                HeightLine rise = line.RiseFrom(before.Line);
                foreach (RoadHeight height in road.Heights)
                {
                    height.Height += rise.At(height.Distance);
                }
            }

            return RoadShapeBuilder.Build(_network, road, _types);
        }

        /// <summary>道路の上に置けなかった端を、切り離す。</summary>
        private static void ReleaseIfOff(RoadNode node, Road road, RoadShape shape)
        {
            RoadNode placed = node.Clone();
            if (shape == null
                || !RoadLocator.TryPlace(placed, road, shape, node.Position, node.OnRoadDistance)
                || (placed.Position - node.Position).Length > SamePoint)
            {
                node.OnRoadId = 0;
                node.OnRoadDistance = 0;
            }
        }

        private static Vec3 Middle(Vec3 a, Vec3 b) => new Vec3((a.X + b.X) / 2, (a.Y + b.Y) / 2, (a.Z + b.Z) / 2);

        /// <returns>点が動いたか。</returns>
        private static bool Place(RoadNode node, Road host, RoadShape shape, DistanceMapper mapper)
        {
            Vec3 old = node.Position;
            if (mapper != null)
            {
                node.OnRoadDistance = mapper.Map(node.OnRoadDistance);
                node.Position = shape.PointAt(node.OnRoadDistance).Position;
            }
            else
            {
                RoadLocator.TryPlace(node, host, shape, old, node.OnRoadDistance);
            }

            if ((node.Position - old).Length > SamePlace)
            {
                return true;
            }

            node.Position = old;
            return false;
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

        /// <summary>変える前の道路。</summary>
        private sealed class OldRoad
        {
            private readonly RoadShape _shape;

            public OldRoad(RoadNetwork network, Road road, RoadShape shape, bool movesHeights)
            {
                _shape = shape;
                CornerCount = road.Corners.Count;
                Line = new HeightLine(network, road, shape.Plan);
                Heights = movesHeights ? road.Clone().Heights : new List<RoadHeight>();
            }

            public int CornerCount { get; }

            public HeightLine Line { get; }

            /// <summary>移す高さの点。</summary>
            public IReadOnlyList<RoadHeight> Heights { get; }

            public DistanceMapper MapTo(RoadShape shape) =>
                shape == null ? null : new DistanceMapper(_shape, shape);
        }
    }
}
