using System;
using System.Collections.Generic;
using System.Linq;

namespace RoadGenerator.Core
{
    /// <summary>
    /// つながりを守りながら道路網を書き換える。断ったときは何も変えない。
    /// つかんで動かす間は、つかむ前の <see cref="RoadNetwork.Clone"/> から毎回やり直す。
    /// </summary>
    public sealed class RoadNetworkEditor
    {
        private const double SamePoint = 0.01;
        private const double ShortestRoad = 0.5;

        /// <summary>これより真後ろに近い継ぎ目では、2本を1本にまとめない。</summary>
        private const double SharpestJoint = 170 * Math.PI / 180;

        private readonly RoadNetwork _network;
        private readonly IRoadTypeSource _types;
        private readonly SortedSet<int> _changedRoadIds = new SortedSet<int>();

        public RoadNetworkEditor(RoadNetwork network, IRoadTypeSource types)
        {
            _network = network;
            _types = types;
            if (network.Version <= RoadNetwork.CurrentVersion)
            {
                // 保存したファイルどうしを合わせると、使用中の番号より戻っていることがある。
                int last = network.Nodes.Select(node => node.Id).Concat(network.Roads.Select(road => road.Id))
                    .DefaultIfEmpty().Max();
                network.NextId = Math.Max(network.NextId, last + 1);
            }
        }

        /// <summary>この編集で変わったすべての道路の番号。小さい順。消えた道路も入る。</summary>
        public IReadOnlyCollection<int> ChangedRoadIds => _changedRoadIds;

        internal IRoadTypeSource Types => _types;

        /// <summary>道路を引く。端が、ほかの道路の端か途中に重なっていれば、そこにつなぐ。途中の点は「いつも最大」の角になる。</summary>
        public EditResult AddRoad(string typeId, IReadOnlyList<Vec3> points) =>
            points.Count < 2
                ? EditResult.Failed(EditError.TooShort)
                : AddRoad(
                    typeId, points[0],
                    points.Skip(1).Take(points.Count - 2).Select(point => new RoadCorner { Position = point }).ToList(),
                    points[points.Count - 1]);

        /// <summary>角の決め方を指定して、道路を引く。つながり方は、点だけを渡すときと同じ。</summary>
        /// <param name="corners">写して使うので、あとで変えても道路は変わらない。</param>
        public EditResult AddRoad(string typeId, Vec3 start, IReadOnlyList<RoadCorner> corners, Vec3 end)
        {
            if (!start.IsFinite || !end.IsFinite || !corners.All(corner => corner.IsFinite))
            {
                return EditResult.Failed(EditError.NotFinite);
            }

            if (_types.Find(typeId) == null)
            {
                return EditResult.Failed(EditError.UnknownType);
            }

            List<RoadCorner> kept = RemoveRepeats(start, corners, end);
            if (Measure(kept.Select(corner => corner.Position).Prepend(start).Append(end).ToList()) < ShortestRoad)
            {
                return EditResult.Failed(EditError.TooShort);
            }

            RoadNode startNode = FindOrAddNode(start);
            RoadNode endNode = FindOrAddNode(end);
            var road = new Road { Id = TakeId(), StartNodeId = startNode.Id, EndNodeId = endNode.Id, TypeId = typeId };
            road.Corners.AddRange(kept);
            _network.Roads.Add(road);

            var removed = new List<int>();
            Road merged = MergeAt(startNode, road, removed);
            merged = MergeAt(endNode, merged, removed);

            AttachToItself(startNode, merged);
            AttachToItself(endNode, merged);

            // 引いた道路の番号は、まだ誰にも知らせていない。まとまって消えたら、知らせない。
            removed.Remove(road.Id);
            return Done(merged.Id, Propagate(merged.Id).Concat(removed));
        }

        /// <summary>道路を消す。付いていた枝道の端は、その場所に残る。</summary>
        public EditResult RemoveRoad(int roadId)
        {
            Road road = _network.FindRoad(roadId);
            if (road == null)
            {
                return EditResult.Failed(EditError.NotFound);
            }

            _network.Roads.Remove(road);
            RemoveUnusedNode(road.StartNodeId);
            RemoveUnusedNode(road.EndNodeId);
            foreach (RoadNode node in _network.Nodes.Where(n => n.OnRoadId == roadId))
            {
                node.OnRoadId = 0;
                node.OnRoadDistance = 0;
            }

            return Done(roadId, new[] { roadId });
        }

        public EditResult SetType(int roadId, string typeId)
        {
            Road road = _network.FindRoad(roadId);
            if (road == null)
            {
                return EditResult.Failed(EditError.NotFound);
            }

            if (_types.Find(typeId) == null)
            {
                return EditResult.Failed(EditError.UnknownType);
            }

            return Change(road, () => road.TypeId = typeId);
        }

        /// <summary>点を動かす。道路の途中に付いている点は、その道路に沿って動く。</summary>
        public EditResult MoveNode(int nodeId, Vec3 position)
        {
            RoadNode node = _network.FindNode(nodeId);
            if (node == null)
            {
                return EditResult.Failed(EditError.NotFound);
            }

            if (!position.IsFinite)
            {
                return EditResult.Failed(EditError.NotFinite);
            }

            RoadNode moved = node.Clone();
            moved.Position = position;
            Road host = _network.FindRoad(node.OnRoadId);
            RoadShape hostShape = host == null ? null : RoadShapeBuilder.Build(_network, host, _types);
            if (hostShape != null)
            {
                RoadLocator.TryPlace(moved, host, hostShape, position, null);
            }

            Road[] roads = _network.Roads.Where(road => road.Uses(nodeId)).ToArray();
            if (roads.Any(road => Measure(PointsOf(road, moved, road.Corners)) < ShortestRoad))
            {
                return EditResult.Failed(EditError.TooShort);
            }

            int[] ids = roads.Select(road => road.Id).ToArray();
            var propagation = new RoadPropagation(_network, _types);
            propagation.Remember(ids);
            node.Position = moved.Position;
            node.OnRoadDistance = moved.OnRoadDistance;
            return Done(0, propagation.Run(ids));
        }

        /// <summary>道路の端を、共有している点や、付いている道路から切り離す。</summary>
        public EditResult Detach(int nodeId, int roadId)
        {
            RoadNode node = _network.FindNode(nodeId);
            Road road = _network.FindRoad(roadId);
            if (node == null || road == null || !road.Uses(nodeId))
            {
                return EditResult.Failed(EditError.NotFound);
            }

            RoadNode added = AddNode(node.Position);
            if (road.EndNodeId == nodeId)
            {
                road.EndNodeId = added.Id;
            }
            else
            {
                road.StartNodeId = added.Id;
            }

            RemoveUnusedNode(nodeId);
            return Done(roadId, new[] { roadId });
        }

        /// <param name="index">足したあとの、角の並びでの番号。</param>
        public EditResult AddCorner(int roadId, int index, Vec3 position)
        {
            Road road = _network.FindRoad(roadId);
            return road == null || index < 0 || index > road.Corners.Count
                ? EditResult.Failed(EditError.NotFound)
                : ChangeCorners(road, corners => corners.Insert(index, new RoadCorner { Position = position }));
        }

        public EditResult MoveCorner(int roadId, int index, Vec3 position)
        {
            Road road = _network.FindRoad(roadId);
            return HasCorner(road, index)
                ? ChangeCorners(road, corners => corners[index].Position = position)
                : EditResult.Failed(EditError.NotFound);
        }

        public EditResult RemoveCorner(int roadId, int index)
        {
            Road road = _network.FindRoad(roadId);
            return HasCorner(road, index)
                ? ChangeCorners(road, corners => corners.RemoveAt(index))
                : EditResult.Failed(EditError.NotFound);
        }

        /// <summary>角の位置と決め方を、まとめて置き換える。</summary>
        public EditResult SetCorner(int roadId, int index, RoadCorner corner)
        {
            Road road = _network.FindRoad(roadId);
            return HasCorner(road, index)
                ? ChangeCorners(road, corners => corners[index] = corner.Clone())
                : EditResult.Failed(EditError.NotFound);
        }

        private static bool HasCorner(Road road, int index) =>
            road != null && index >= 0 && index < road.Corners.Count;

        /// <summary>同じ場所に続く角を1つにし、写しを返す。</summary>
        private static List<RoadCorner> RemoveRepeats(Vec3 start, IReadOnlyList<RoadCorner> corners, Vec3 end)
        {
            var kept = new List<RoadCorner>();
            foreach (RoadCorner corner in corners)
            {
                Vec3 last = kept.Count == 0 ? start : kept[kept.Count - 1].Position;
                if (!IsSamePlace(corner.Position, last))
                {
                    kept.Add(corner.Clone());
                }
            }

            while (kept.Count > 0 && IsSamePlace(kept[kept.Count - 1].Position, end))
            {
                kept.RemoveAt(kept.Count - 1);
            }

            return kept;
        }

        private static bool IsSamePlace(Vec3 a, Vec3 b) => (a.Plan - b.Plan).Length <= SamePoint;

        private static double Measure(IReadOnlyList<Vec3> points)
        {
            double length = 0;
            for (int i = 1; i < points.Count; i++)
            {
                length += (points[i].Plan - points[i - 1].Plan).Length;
            }

            return length;
        }

        private EditResult ChangeCorners(Road road, Action<List<RoadCorner>> edit)
        {
            List<RoadCorner> corners = road.Clone().Corners;
            edit(corners);
            if (!corners.All(corner => corner.IsFinite))
            {
                return EditResult.Failed(EditError.NotFinite);
            }

            if (Measure(PointsOf(road, null, corners)) < ShortestRoad)
            {
                return EditResult.Failed(EditError.TooShort);
            }

            return Change(road, () => road.Corners = corners);
        }

        private EditResult Change(Road road, Action edit)
        {
            var propagation = new RoadPropagation(_network, _types);
            propagation.Remember(new[] { road.Id });
            edit();
            return Done(road.Id, propagation.Run(new[] { road.Id }));
        }

        private IEnumerable<int> Propagate(int roadId) =>
            new RoadPropagation(_network, _types).Run(new[] { roadId });

        /// <param name="moved">動かしたあとの点。動かさないときは null。</param>
        private List<Vec3> PointsOf(Road road, RoadNode moved, List<RoadCorner> corners)
        {
            var points = new List<Vec3>();
            AddNodePoint(road.StartNodeId);
            points.AddRange(corners.Select(corner => corner.Position));
            AddNodePoint(road.EndNodeId);
            return points;

            void AddNodePoint(int id)
            {
                RoadNode node = moved != null && moved.Id == id ? moved : _network.FindNode(id);
                if (node != null)
                {
                    points.Add(node.Position);
                }
            }
        }

        private EditResult Done(int roadId, IEnumerable<int> changedRoadIds)
        {
            EditResult result = EditResult.Done(roadId, changedRoadIds);
            _changedRoadIds.UnionWith(result.ChangedRoadIds);
            return result;
        }

        private int TakeId() => _network.NextId++;

        private RoadNode AddNode(Vec3 position)
        {
            var node = new RoadNode { Id = TakeId(), Position = position };
            _network.Nodes.Add(node);
            return node;
        }

        private void RemoveUnusedNode(int nodeId)
        {
            if (!_network.Roads.Any(road => road.Uses(nodeId)))
            {
                _network.Nodes.RemoveAll(node => node.Id == nodeId);
            }
        }

        private RoadNode FindOrAddNode(Vec3 position)
        {
            RoadNode near = _network.Nodes
                .Where(node => (node.Position - position).Length <= SamePoint)
                .OrderBy(node => (node.Position - position).Length)
                .FirstOrDefault();
            if (near != null)
            {
                return near;
            }

            RoadNode added = AddNode(position);
            foreach (Road road in _network.Roads.Where(road => IsNear(road, position)))
            {
                RoadShape shape = RoadShapeBuilder.Build(_network, road, _types);
                if (shape != null)
                {
                    RoadNode placed = added.Clone();
                    if (RoadLocator.TryPlace(placed, road, shape, position, null)
                        && (placed.Position - position).Length <= SamePoint)
                    {
                        added.Position = placed.Position;
                        added.OnRoadId = road.Id;
                        added.OnRoadDistance = placed.OnRoadDistance;
                        break;
                    }
                }
            }

            return added;
        }

        /// <summary>道路が通るかもしれない四角の中か。形を計算する前に、遠い道路を除くために使う。</summary>
        private bool IsNear(Road road, Vec3 position)
        {
            List<Vec3> points = PointsOf(road, null, road.Corners);
            return points.Count > 0
                && points.Min(p => p.X) - SamePoint <= position.X && position.X <= points.Max(p => p.X) + SamePoint
                && points.Min(p => p.Z) - SamePoint <= position.Z && position.Z <= points.Max(p => p.Z) + SamePoint;
        }

        /// <summary>引いた道路の端が、その道路自身の途中に重なっていれば、そこに付ける。</summary>
        private void AttachToItself(RoadNode node, Road road)
        {
            bool isOwnEnd = road.Uses(node.Id) && road.StartNodeId != road.EndNodeId;
            if (!isOwnEnd || node.OnRoadId != 0 || _network.Roads.Count(r => r.Uses(node.Id)) > 1)
            {
                return;
            }

            RoadShape shape = RoadShapeBuilder.Build(_network, road, _types);
            RoadNode placed = node.Clone();
            if (shape == null || !RoadLocator.TryPlace(placed, road, shape, node.Position, null))
            {
                return;
            }

            double fromEnd = road.StartNodeId == node.Id ? placed.OnRoadDistance : shape.Length - placed.OnRoadDistance;
            if (fromEnd >= ShortestRoad && (placed.Position - node.Position).Length <= SamePoint)
            {
                node.OnRoadId = road.Id;
                node.OnRoadDistance = placed.OnRoadDistance;
            }
        }

        /// <summary>2本をつなぐと、点の所でほぼ真後ろへ折り返すか。</summary>
        private bool IsFoldedBack(RoadNode node, Road first, Road second)
        {
            Vec2 a = DirectionFrom(node, first);
            Vec2 b = DirectionFrom(node, second);
            return Vec2.Dot(a, b) > Math.Cos(Math.PI - SharpestJoint);
        }

        /// <summary>道路の端から、その道路がのびる向き。</summary>
        private Vec2 DirectionFrom(RoadNode node, Road road)
        {
            List<Vec3> points = PointsOf(road, null, road.Corners);
            if (road.EndNodeId == node.Id)
            {
                points.Reverse();
            }

            foreach (Vec3 point in points)
            {
                Vec2 line = point.Plan - node.Position.Plan;
                if (line.Length > SamePoint)
                {
                    return line.Normalized();
                }
            }

            return new Vec2(0, 0);
        }

        /// <summary>点に集まる端が、同じ種類で当たり判定の有無も同じ2本だけなら、1本にまとめる。</summary>
        /// <param name="removed">まとまって消えた道路の番号を足す。</param>
        /// <returns><paramref name="road"/> か、まとめて残った道路。</returns>
        private Road MergeAt(RoadNode node, Road road, List<int> removed)
        {
            Road[] roads = _network.Roads.Where(r => r.Uses(node.Id)).ToArray();
            if (node.OnRoadId != 0 || roads.Length != 2 || roads[0].TypeId != roads[1].TypeId
                || roads[0].HasCollider != roads[1].HasCollider
                || roads.Any(r => r.StartNodeId == r.EndNodeId) || IsFoldedBack(node, roads[0], roads[1]))
            {
                return road;
            }

            Road kept = roads[0].Id < roads[1].Id ? roads[0] : roads[1];
            Road other = roads[0].Id < roads[1].Id ? roads[1] : roads[0];
            RoadShape keptShape = RoadShapeBuilder.Build(_network, kept, _types);
            RoadShape otherShape = RoadShapeBuilder.Build(_network, other, _types);
            if (keptShape == null || otherShape == null)
            {
                return road;
            }

            bool isAfter = kept.EndNodeId == node.Id;
            bool isReversed = isAfter ? other.EndNodeId == node.Id : other.StartNodeId == node.Id;
            int farNodeId = other.StartNodeId == node.Id ? other.EndNodeId : other.StartNodeId;
            List<RoadCorner> corners = isReversed
                ? Enumerable.Reverse(other.Corners).Select(corner => corner.Reversed()).ToList()
                : other.Corners;
            var joint = new RoadCorner { Position = node.Position };
            if (isAfter)
            {
                kept.Corners.Add(joint);
                kept.Corners.AddRange(corners);
                kept.EndNodeId = farNodeId;
            }
            else
            {
                kept.Corners.Insert(0, joint);
                kept.Corners.InsertRange(0, corners);
                kept.StartNodeId = farNodeId;
            }

            _network.Roads.Remove(other);
            _network.Nodes.Remove(node);
            removed.Add(other.Id);
            RoadShape shape = RoadShapeBuilder.Build(_network, kept, _types);
            bool otherKeepsStart = other.StartNodeId == farNodeId;
            var keptMapper = new DistanceMapper(keptShape, shape, false, isAfter, !isAfter);
            var otherMapper = new DistanceMapper(otherShape, shape, isReversed, otherKeepsStart, !otherKeepsStart);
            kept.Ranges = kept.Ranges.Select(keptMapper.Map).Concat(other.Ranges.Select(otherMapper.Map)).ToList();

            // 付いている点は、距離だけを直しておく。位置は、このあと道路をたどって直すときに決まる。
            foreach (RoadNode attached in _network.Nodes.Where(n => n.OnRoadId == kept.Id || n.OnRoadId == other.Id))
            {
                DistanceMapper mapper = attached.OnRoadId == kept.Id ? keptMapper : otherMapper;
                attached.OnRoadDistance = mapper.Map(attached.OnRoadDistance);
                attached.OnRoadId = kept.Id;
            }

            return kept;
        }
    }
}
