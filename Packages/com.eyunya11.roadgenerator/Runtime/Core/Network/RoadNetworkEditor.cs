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
        private const double FlatTurn = 0.5 * Math.PI / 180;

        /// <summary>これより真後ろに近い継ぎ目では、2本を1本にまとめない。</summary>
        private const double SharpestJoint = 170 * Math.PI / 180;

        private readonly RoadNetwork _network;
        private readonly IRoadTypeSource _types;
        private readonly SortedSet<int> _changedRoadIds = new SortedSet<int>();
        private readonly CrossingUpdater _crossings;
        private readonly JunctionEditUpdater _edits;
        private readonly EquipmentEditing _equipment;

        public RoadNetworkEditor(RoadNetwork network, IRoadTypeSource types)
        {
            _network = network;
            _types = types;
            _crossings = new CrossingUpdater(network, types);
            _edits = new JunctionEditUpdater(network);
            _equipment = new EquipmentEditing(network, types, TakeId, Done);
            if (network.Version <= RoadNetwork.CurrentVersion)
            {
                // 保存したファイルどうしを合わせると、使用中の番号より戻っていることがある。
                int last = network.Nodes.Select(node => node.Id).Concat(network.Roads.Select(road => road.Id))
                    .Concat(network.Crossings.Select(crossing => crossing.Id))
                    .Concat(network.Crosswalks.Select(crosswalk => crosswalk.Id)).DefaultIfEmpty().Max();
                network.NextId = Math.Max(network.NextId, last + 1);
            }
        }

        /// <summary>この編集で変わったすべての道路の番号。小さい順。消えた道路も入る。</summary>
        public IReadOnlyCollection<int> ChangedRoadIds => _changedRoadIds;

        internal RoadNetwork Network => _network;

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
        public EditResult AddRoad(string typeId, Vec3 start, IReadOnlyList<RoadCorner> corners, Vec3 end) =>
            AddRoad(new Road { TypeId = typeId, Corners = corners.ToList() }, start, end);

        /// <param name="template">種類、角、高さの点、当たり判定を写して使う。場所ごとの変更も写す。</param>
        /// <param name="keepsSides">左右が違う種類で、足す道路の左右が入れ替わるときは、ほかの道路とまとめないか。</param>
        internal EditResult AddRoad(Road template, Vec3 start, Vec3 end, bool keepsSides = false) =>
            AddRoad(template, start, end, () => (FindOrAddNode(start), FindOrAddNode(end)), keepsSides);

        /// <summary>今ある2つの端を結ぶ。同じ場所にほかの端が重なっていても、渡した端につなぐ。</summary>
        internal EditResult AddRoad(Road template, RoadNode start, RoadNode end) =>
            AddRoad(template, start.Position, end.Position, () => (start, end));

        /// <param name="takeNodes">端の点を決める。道路を作れると分かってから呼ぶ。</param>
        private EditResult AddRoad(
            Road template, Vec3 start, Vec3 end, Func<(RoadNode Start, RoadNode End)> takeNodes,
            bool keepsSides = false)
        {
            if (!start.IsFinite || !end.IsFinite || !template.Corners.All(corner => corner.IsFinite)
                || !template.Heights.All(height => height.IsFinite))
            {
                return EditResult.Failed(EditError.NotFinite);
            }

            if (_types.Find(template.TypeId) == null)
            {
                return EditResult.Failed(EditError.UnknownType);
            }

            List<RoadCorner> kept = RemoveRepeats(start, template.Corners, end);
            if (Measure(kept.Select(corner => corner.Position).Prepend(start).Append(end).ToList()) < ShortestRoad)
            {
                return EditResult.Failed(EditError.TooShort);
            }

            (RoadNode startNode, RoadNode endNode) = takeNodes();
            Road road = template.Clone();
            road.Id = TakeId();
            road.StartNodeId = startNode.Id;
            road.EndNodeId = endNode.Id;
            road.Corners = kept;
            _network.Roads.Add(road);

            var removed = new List<int>();
            int newRoadId = keepsSides ? 0 : road.Id;
            Road merged = MergeAt(startNode, road, removed, newRoadId);
            merged = MergeAt(endNode, merged, removed, newRoadId);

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
            _network.Crossings.RemoveAll(crossing => crossing.Uses(roadId));
            _network.Crosswalks.RemoveAll(crosswalk => crosswalk.RoadId == roadId);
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

        /// <summary>
        /// 種類の中身が変わったあとに、その種類の道路の枝道と、場所ごとの変更を、新しい形に合わせる。
        /// 種類が一覧から消えたときも使える。
        /// </summary>
        /// <param name="before">直す前の種類の写し。</param>
        /// <returns><see cref="EditResult.ChangedRoadIds"/> に、その種類の道路と、付いてきた道路が入る。</returns>
        public EditResult TypeChanged(RoadType before)
        {
            int[] ids = _network.Roads.Where(road => road.TypeId == before.Id).Select(road => road.Id).ToArray();
            var propagation = new RoadPropagation(_network, _types);
            propagation.Remember(ids, oldTypes: new RoadTypeLibrary(new[] { before }));

            // 幅が変わると、主の道路が入れ替わることがあるので、交わる相手も入れる。
            IEnumerable<int> crossed = _network.Crossings.Where(crossing => ids.Any(crossing.Uses))
                .SelectMany(crossing => new[] { crossing.FirstRoadId, crossing.SecondRoadId })
                .Where(id => _network.FindRoad(id) != null);
            return Done(0, propagation.Run(ids).Union(crossed));
        }

        /// <summary>点を動かす。道路の途中に付いている点は、その道路に沿って動く。</summary>
        public EditResult MoveNode(int nodeId, Vec3 position)
        {
            RoadNode node = _network.FindNode(nodeId);
            return node == null
                ? EditResult.Failed(EditError.NotFound)
                : Move(new Dictionary<int, Vec3> { [nodeId] = position }, Array.Empty<RoadPointId>(), default);
        }

        /// <summary>
        /// 端と角を、まとめて同じだけ動かす。道路の途中に付いている端は、その道路も動くなら一緒に動き、
        /// 動かないならその道路に沿って動く。
        /// </summary>
        public EditResult MovePoints(IReadOnlyCollection<RoadPointId> points, Vec3 offset)
        {
            bool isFound = points.Count > 0 && points.All(point => point.IsNode
                ? _network.FindNode(point.NodeId) != null
                : HasCorner(_network.FindRoad(point.RoadId), point.CornerIndex));
            if (!isFound)
            {
                return EditResult.Failed(EditError.NotFound);
            }

            Dictionary<int, Vec3> nodes = points.Where(point => point.IsNode).Select(point => point.NodeId).Distinct()
                .ToDictionary(id => id, id => _network.FindNode(id).Position + offset);
            return Move(nodes, points.Where(point => !point.IsNode).Distinct().ToArray(), offset);
        }

        /// <summary>
        /// 動かした端を、同じ場所にある別の端か、ほかの道路の途中につなぐ。同じ種類の2本だけになったら、1本にまとめる。
        /// つなぐ相手がなければ、何も変えない。
        /// </summary>
        /// <returns><see cref="EditResult.RoadId"/> は、つないだ道路か、まとめて残った道路。つながなければ0。</returns>
        public EditResult JoinEnd(int nodeId)
        {
            RoadNode node = _network.FindNode(nodeId);
            Road[] roads = _network.Roads.Where(road => road.Uses(nodeId)).ToArray();
            if (node == null || roads.Length == 0)
            {
                return EditResult.Failed(EditError.NotFound);
            }

            if (node.OnRoadId != 0)
            {
                return Done(0, Array.Empty<int>());
            }

            RoadNode other = FindNodeAt(node.Position, nodeId);
            if (other == null)
            {
                AttachToRoad(node);
                if (node.OnRoadId == 0)
                {
                    AttachToItself(node, roads[0]);
                }

                return node.OnRoadId == 0
                    ? Done(0, Array.Empty<int>())
                    : Done(roads[0].Id, new RoadPropagation(_network, _types).Run(roads.Select(road => road.Id)));
            }

            ReplaceNode(node, other);
            var removed = new List<int>();
            Road joined = MergeAt(other, roads[0], removed);
            IEnumerable<int> left = roads.Select(road => road.Id).Append(joined.Id).Except(removed);
            return Done(joined.Id, new RoadPropagation(_network, _types).Run(left).Concat(removed));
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

        /// <summary>
        /// 道路を、途中で2本に分ける。形は変えない。始点側が元の番号を残す。枝道の付け根で分けると、枝道もその端につながる。
        /// </summary>
        /// <returns>
        /// <see cref="EditResult.RoadId"/> は終点側の道路。制御点で直したカーブの途中では <see cref="EditError.NotFound"/>。
        /// </returns>
        public EditResult Split(int roadId, double distance)
        {
            Road road = _network.FindRoad(roadId);
            RoadShape shape = road == null ? null : RoadShapeBuilder.Build(_network, road, _types);
            if (shape == null)
            {
                return EditResult.Failed(EditError.NotFound);
            }

            if (!Vec3.IsNumber(distance))
            {
                return EditResult.Failed(EditError.NotFinite);
            }

            // 交差点の中で分けると短い切れ端ができるので、交わる所ちょうどで分け、相手の道路に付ける。
            RoadCrossing crossing = _network.Crossings.Find(c => c.IsJunction && DistanceNear(c, roadId, distance) != null);
            distance = crossing == null ? distance : DistanceNear(crossing, roadId, distance).Value;
            if (distance < ShortestRoad || shape.Length - distance < ShortestRoad)
            {
                return EditResult.Failed(EditError.TooShort);
            }

            // 交差点に合わせた高さは、分けたあとに決め直す。道路の高さの点にしてしまうと、交わりがなくなっても残る。
            RoadShape unmatched = RoadShapeBuilder.Build(_network, road, _types, false);
            bool isSplit = RoadSplitter.TrySplit(
                road, unmatched, _network.FindNode(road.StartNodeId).Position.Plan,
                _network.FindNode(road.EndNodeId).Position.Plan, distance, _types.Find(road.TypeId),
                out Road first, out Road second);
            if (!isSplit)
            {
                return EditResult.Failed(EditError.NotFound);
            }

            Road other = _network.FindRoad(crossing?.FirstRoadId == roadId ? crossing.SecondRoadId : crossing?.FirstRoadId ?? 0);
            if (other != null && other != road)
            {
                JointHeights.Keep(_network, crossing, other, _types);
            }

            RoadNode joint = AddNode(shape.PointAt(distance).Position);
            second.Id = TakeId();
            _edits.Splitting(road, distance, second.Id);
            road.Corners = first.Corners;
            road.Heights = first.Heights;
            road.Ranges = first.Ranges;
            road.EndNodeId = joint.Id;
            second.StartNodeId = joint.Id;
            _network.Roads.Add(second);

            var edited = new List<int> { road.Id, second.Id };
            foreach (RoadNode node in _network.Nodes.Where(n => n.OnRoadId == roadId).ToArray())
            {
                if (Math.Abs(node.OnRoadDistance - distance) <= SamePoint)
                {
                    edited.AddRange(ReplaceNode(node, joint));
                }
                else if (node.OnRoadDistance > distance)
                {
                    node.OnRoadId = second.Id;
                    node.OnRoadDistance -= distance;
                }
            }

            foreach (RoadCrosswalk crosswalk in _network.Crosswalks.Where(c => c.RoadId == roadId && c.Distance > distance))
            {
                crosswalk.RoadId = second.Id;
                crosswalk.Distance -= distance;
            }

            MoveCrossings(roadId, distance, second.Id);
            if (crossing != null)
            {
                // 自分自身と交わる所では、もう一方の距離が相手になる。
                bool isFirst = Math.Abs(crossing.FirstDistance - distance) <= SamePoint
                    && (crossing.FirstRoadId == roadId || crossing.FirstRoadId == second.Id);
                _network.Crossings.Remove(crossing);
                joint.OnRoadId = isFirst ? crossing.SecondRoadId : crossing.FirstRoadId;
                joint.OnRoadDistance = isFirst ? crossing.SecondDistance : crossing.FirstDistance;
                edited.Add(joint.OnRoadId);
            }

            return Done(second.Id, new RoadPropagation(_network, _types).Run(edited));
        }

        /// <returns>その道路での交わりの距離。<paramref name="distance"/> の近くでなければ null。</returns>
        private static double? DistanceNear(RoadCrossing crossing, int roadId, double distance) =>
            crossing.FirstRoadId == roadId && Math.Abs(crossing.FirstDistance - distance) <= ShortestRoad
                ? crossing.FirstDistance
                : crossing.SecondRoadId == roadId && Math.Abs(crossing.SecondDistance - distance) <= ShortestRoad
                    ? crossing.SecondDistance
                    : (double?)null;

        /// <summary>分けた所より先の交わりを、終点側の道路に付け替える。</summary>
        private void MoveCrossings(int roadId, double distance, int secondId)
        {
            foreach (RoadCrossing crossing in _network.Crossings)
            {
                if (crossing.FirstRoadId == roadId && crossing.FirstDistance > distance)
                {
                    crossing.FirstRoadId = secondId;
                    crossing.FirstDistance -= distance;
                }

                if (crossing.SecondRoadId == roadId && crossing.SecondDistance > distance)
                {
                    crossing.SecondRoadId = secondId;
                    crossing.SecondDistance -= distance;
                }
            }
        }

        /// <summary>交差点の種類を手で決めるか、自動に戻す。</summary>
        /// <param name="placeId">点か交わりの番号。まとまった交差点では、いちばん小さい番号。</param>
        public EditResult SetJunctionControl(int placeId, JunctionControl control) =>
            _equipment.SetControl(placeId, control);

        /// <summary>口の設備を手で決める。同じ口の前の変更と入れ替える。</summary>
        public EditResult SetMouths(IReadOnlyList<(int PlaceId, MouthEdit Edit)> mouths) => _equipment.SetMouths(mouths);

        /// <summary>信号の形と秒数を手で決める。前の変更と入れ替える。</summary>
        /// <param name="placeId">点か交わりの番号。まとまった交差点では、いちばん小さい番号。</param>
        /// <param name="signal">空なら、自動に戻す。</param>
        /// <returns>使えない数字があれば <see cref="EditError.OutOfRange"/>。</returns>
        public EditResult SetSignal(int placeId, SignalEdit signal) => _equipment.SetSignal(placeId, signal);

        /// <summary>手で変えた設備を、すべて自動に戻す。</summary>
        public EditResult ClearJunctionEdits(IEnumerable<int> placeIds) => _equipment.Clear(placeIds);

        /// <summary>道路の途中に横断歩道を足す。</summary>
        /// <returns>交差点などに近すぎれば <see cref="EditError.NoRoom"/>。</returns>
        public EditResult AddCrosswalk(int roadId, double distance) => _equipment.AddCrosswalk(roadId, distance);

        /// <summary>道路の途中の横断歩道を、道路に沿って動かす。</summary>
        public EditResult MoveCrosswalk(int crosswalkId, double distance) =>
            _equipment.MoveCrosswalk(crosswalkId, distance);

        public EditResult RemoveCrosswalk(int crosswalkId) => _equipment.RemoveCrosswalk(crosswalkId);

        /// <summary>道路の途中の横断歩道に、押しボタン式の信号を付けるか外す。</summary>
        public EditResult SetCrosswalkButton(int crosswalkId, bool hasButton) =>
            _equipment.SetCrosswalkButton(crosswalkId, hasButton);

        /// <summary>「交差点にしない」と決めるか、その印を外す。</summary>
        public EditResult SetCrossingIgnored(int crossingId, bool isIgnored)
        {
            RoadCrossing crossing = _network.FindCrossing(crossingId);
            if (crossing == null)
            {
                return EditResult.Failed(EditError.NotFound);
            }

            crossing.IsIgnored = isIgnored;
            return Done(0, new[] { crossing.FirstRoadId, crossing.SecondRoadId });
        }

        /// <summary>指定した道路の、前からあった重なりを、交わりにする。</summary>
        /// <returns>重なりがなければ <see cref="EditError.NotFound"/>。</returns>
        public EditResult AddCrossings(IEnumerable<int> roadIds) =>
            AddCrossings(OverlapFinder.Find(new RoadIndex(_network, _types), roadIds));

        /// <summary>前からあった重なりを1か所だけ、交わりにする。</summary>
        /// <returns>もう重なっていなければ <see cref="EditError.NotFound"/>。</returns>
        public EditResult AddCrossing(RoadOverlap overlap) => AddCrossings(
            OverlapFinder.Find(new RoadIndex(_network, _types), new[] { overlap.FirstRoadId })
                .Where(found => found.IsSamePair(overlap.FirstRoadId, overlap.SecondRoadId)
                    && (found.Meeting.Position - overlap.Meeting.Position).Length <= SamePoint)
                .Take(1).ToArray());

        private EditResult AddCrossings(IReadOnlyList<RoadOverlap> overlaps)
        {
            foreach (RoadOverlap overlap in overlaps)
            {
                _crossings.Add(overlap, TakeId());
            }

            return overlaps.Count == 0
                ? EditResult.Failed(EditError.NotFound)
                : Done(0, overlaps.SelectMany(overlap => new[] { overlap.FirstRoadId, overlap.SecondRoadId }));
        }

        /// <summary>この端に集まる2本を、<see cref="Join"/> で1本にできるか。</summary>
        public bool CanJoin(int nodeId)
        {
            RoadNode node = _network.FindNode(nodeId);
            return node != null
                && CanMerge(node, _network.Roads.Where(road => road.Uses(nodeId)).ToArray(), isAsked: true);
        }

        /// <summary>端をなくし、そこに集まる2本を1本にする。折れていれば角になり、まっすぐなら点は残らない。</summary>
        /// <returns>1本にできない端では <see cref="EditError.NotFound"/>。</returns>
        public EditResult Join(int nodeId)
        {
            if (!CanJoin(nodeId))
            {
                return EditResult.Failed(EditError.NotFound);
            }

            RoadNode node = _network.FindNode(nodeId);
            var removed = new List<int>();
            Road joined = MergeAt(node, _network.Roads.First(road => road.Uses(nodeId)), removed, isAsked: true);
            Road host = _network.FindRoad(node.OnRoadId);
            if (host != null && JointHeights.Release(_network, joined, host, node, _types))
            {
                removed.Add(host.Id);
            }

            var changed = new SortedSet<int>(Propagate(joined.Id).Concat(removed));
            int joint = joined.Corners.FindIndex(corner => corner.Position.Equals(node.Position));
            if (IsNeedless(joined, joint))
            {
                changed.UnionWith(Change(joined, () => joined.Corners.RemoveAt(joint)).ChangedRoadIds);
            }

            return Done(joined.Id, changed);
        }

        /// <summary>道路の始点と終点を入れ替える。通る場所は変えない。左右が違う種類では、歩道などが反対側へ移る。</summary>
        public EditResult Reverse(int roadId)
        {
            Road road = _network.FindRoad(roadId);
            RoadShape before = road == null ? null : RoadShapeBuilder.Build(_network, road, _types);
            if (before == null)
            {
                return EditResult.Failed(EditError.NotFound);
            }

            (road.StartNodeId, road.EndNodeId) = (road.EndNodeId, road.StartNodeId);
            road.Corners = Enumerable.Reverse(road.Corners).Select(corner => corner.Reversed()).ToList();
            var mapper = new DistanceMapper(before, RoadShapeBuilder.Build(_network, road, _types), true);
            road.Ranges = road.Ranges.Select(mapper.Map).ToList();
            road.Heights = road.Heights.Select(mapper.Map).ToList();
            foreach (RoadNode node in _network.Nodes.Where(n => n.OnRoadId == roadId))
            {
                node.OnRoadDistance = mapper.Map(node.OnRoadDistance);
            }

            foreach (RoadCrosswalk crosswalk in _network.Crosswalks.Where(c => c.RoadId == roadId))
            {
                crosswalk.Distance = mapper.Map(crosswalk.Distance);
            }

            _edits.Reversed(roadId);

            return Done(roadId, Propagate(roadId));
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

        /// <summary>場所ごとの変更を最後に足す。道路からはみ出す分は切る。</summary>
        public EditResult AddRange(int roadId, RoadRange range)
        {
            Road road = _network.FindRoad(roadId);
            return WithRange(road, range, clipped => road.Ranges.Add(clipped));
        }

        /// <summary>場所ごとの変更を置き換える。道路からはみ出す分は切る。</summary>
        public EditResult ChangeRange(int roadId, int index, RoadRange range)
        {
            Road road = _network.FindRoad(roadId);
            return HasRange(road, index)
                ? WithRange(road, range, clipped => road.Ranges[index] = clipped)
                : EditResult.Failed(EditError.NotFound);
        }

        public EditResult RemoveRange(int roadId, int index)
        {
            Road road = _network.FindRoad(roadId);
            if (!HasRange(road, index))
            {
                return EditResult.Failed(EditError.NotFound);
            }

            road.Ranges.RemoveAt(index);
            return Done(roadId, new[] { roadId });
        }

        /// <summary>
        /// 端の位置と、道路の角と高さの点を、まとめて置き換える。
        /// 渡した高さの点は、端が動いてもそのまま使う。端が動いただけの道路の高さの点は、端に付いていく。
        /// </summary>
        /// <param name="nodes">端の行き先。</param>
        /// <param name="lines">道路の番号と、新しい形。写して使う。</param>
        public EditResult Reshape(IReadOnlyDictionary<int, Vec3> nodes, IReadOnlyDictionary<int, RoadLine> lines)
        {
            if (nodes.Keys.Any(id => _network.FindNode(id) == null) || lines.Keys.Any(id => _network.FindRoad(id) == null))
            {
                return EditResult.Failed(EditError.NotFound);
            }

            bool isFinite = nodes.Values.All(position => position.IsFinite) && lines.Values.All(line =>
                line.Corners.All(corner => corner.IsFinite) && (line.Heights == null || line.Heights.All(height => height.IsFinite)));
            if (!isFinite)
            {
                return EditResult.Failed(EditError.NotFinite);
            }

            var moved = new Dictionary<int, RoadNode>();
            foreach (KeyValuePair<int, Vec3> target in nodes)
            {
                RoadNode node = _network.FindNode(target.Key).Clone();
                node.Position = target.Value;
                moved[node.Id] = node;
            }

            return Apply(
                moved,
                lines.ToDictionary(line => line.Key, line => line.Value.Corners.Select(corner => corner.Clone()).ToList()),
                lines.Where(line => line.Value.Heights != null).ToDictionary(
                    line => line.Key, line => line.Value.Heights.Select(height => height.Clone()).ToList()));
        }

        /// <param name="nodes">端の行き先。</param>
        /// <param name="corners"><paramref name="offset"/> だけ動かす角。</param>
        private EditResult Move(
            IReadOnlyDictionary<int, Vec3> nodes, IReadOnlyCollection<RoadPointId> corners, Vec3 offset)
        {
            if (!offset.IsFinite || !nodes.Values.All(position => position.IsFinite))
            {
                return EditResult.Failed(EditError.NotFinite);
            }

            // 付いている道路も動く点は、このあと道路をたどって直すときに、元と同じ距離の所へ決まる。
            var moving = new HashSet<int>(corners.Select(corner => corner.RoadId));
            moving.UnionWith(_network.Roads
                .Where(road => nodes.Keys.Any(id => road.Uses(id) && _network.FindNode(id).OnRoadId == 0))
                .Select(road => road.Id));

            // 動く道路に付いた端で結ばれている道路も動く。枝道の枝道まで、増えなくなるまで足す。
            int count;
            do
            {
                count = moving.Count;
                moving.UnionWith(_network.Roads
                    .Where(road => nodes.Keys.Any(id =>
                        road.Uses(id) && moving.Contains(_network.FindNode(id).OnRoadId)))
                    .Select(road => road.Id));
            }
            while (moving.Count > count);

            var moved = new Dictionary<int, RoadNode>();
            foreach (KeyValuePair<int, Vec3> target in nodes)
            {
                RoadNode node = _network.FindNode(target.Key).Clone();
                node.Position = target.Value;
                Road host = moving.Contains(node.OnRoadId) ? null : _network.FindRoad(node.OnRoadId);
                RoadShape hostShape = host == null ? null : RoadShapeBuilder.Build(_network, host, _types);
                if (hostShape != null)
                {
                    RoadLocator.TryPlace(node, host, hostShape, target.Value, null);
                }

                moved[node.Id] = node;
            }

            Dictionary<int, List<RoadCorner>> edited = corners.Select(corner => corner.RoadId).Distinct()
                .ToDictionary(id => id, id => _network.FindRoad(id).Clone().Corners);
            foreach (RoadPointId corner in corners)
            {
                edited[corner.RoadId][corner.CornerIndex].Position += offset;
            }

            return Apply(moved, edited, new Dictionary<int, List<RoadHeight>>());
        }

        /// <summary>点、角、高さの点をまとめて書き換え、付いているものを1回で直す。</summary>
        /// <param name="moved">書き換えたあとの点。</param>
        /// <param name="corners">角を置き換える道路。</param>
        /// <param name="heights">高さの点を置き換える道路。</param>
        private EditResult Apply(
            IReadOnlyDictionary<int, RoadNode> moved, IReadOnlyDictionary<int, List<RoadCorner>> corners,
            IReadOnlyDictionary<int, List<RoadHeight>> heights)
        {
            Road[] roads = _network.Roads
                .Where(road => corners.ContainsKey(road.Id) || heights.ContainsKey(road.Id) || moved.Keys.Any(road.Uses))
                .ToArray();
            if (roads.Any(road => Measure(PointsOf(road, moved, CornersOf(road))) < ShortestRoad))
            {
                return EditResult.Failed(EditError.TooShort);
            }

            int[] ids = roads.Select(road => road.Id).ToArray();
            var propagation = new RoadPropagation(_network, _types);
            propagation.Remember(ids.Where(heights.ContainsKey), false);
            propagation.Remember(ids.Where(id => !heights.ContainsKey(id)));
            foreach (RoadNode node in moved.Values)
            {
                RoadNode saved = _network.FindNode(node.Id);
                saved.Position = node.Position;
                saved.OnRoadDistance = node.OnRoadDistance;
            }

            foreach (Road road in roads)
            {
                road.Corners = CornersOf(road);
                road.Heights = heights.TryGetValue(road.Id, out List<RoadHeight> found) ? found : road.Heights;
            }

            return Done(0, propagation.Run(ids));

            List<RoadCorner> CornersOf(Road road) =>
                corners.TryGetValue(road.Id, out List<RoadCorner> found) ? found : road.Corners;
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

        /// <summary>範囲を道路の中に収め、写しを渡す。</summary>
        private EditResult WithRange(Road road, RoadRange range, Action<RoadRange> put)
        {
            RoadShape shape = road == null ? null : RoadShapeBuilder.Build(_network, road, _types);
            if (shape == null)
            {
                return EditResult.Failed(EditError.NotFound);
            }

            if (!Vec3.IsNumber(range.Start) || !Vec3.IsNumber(range.End))
            {
                return EditResult.Failed(EditError.NotFinite);
            }

            RoadRange clipped = range.Clone();
            clipped.Start = Math.Max(0, range.Start);
            clipped.End = Math.Min(shape.Length, range.End);
            if (clipped.Start >= clipped.End)
            {
                return EditResult.Failed(EditError.TooShort);
            }

            put(clipped);
            return Done(road.Id, new[] { road.Id });
        }

        private static bool HasRange(Road road, int index) => road != null && index >= 0 && index < road.Ranges.Count;

        /// <param name="moved">動かしたあとの点。動かさないときは null。</param>
        private List<Vec3> PointsOf(Road road, IReadOnlyDictionary<int, RoadNode> moved, List<RoadCorner> corners)
        {
            var points = new List<Vec3>();
            AddNodePoint(road.StartNodeId);
            points.AddRange(corners.Select(corner => corner.Position));
            AddNodePoint(road.EndNodeId);
            return points;

            void AddNodePoint(int id)
            {
                RoadNode node = moved != null && moved.TryGetValue(id, out RoadNode found) ? found : _network.FindNode(id);
                if (node != null)
                {
                    points.Add(node.Position);
                }
            }
        }

        private EditResult Done(int roadId, IEnumerable<int> changedRoadIds)
        {
            changedRoadIds = _crossings.Update(changedRoadIds, TakeId);
            _edits.Update();
            RaiseVersion(RoadNetwork.HeightsVersion, road => road.Heights.Count > 0);
            RaiseVersion(
                RoadNetwork.ObjectsVersion, road => road.Ranges.Any(range => range.Kind == RangeKind.Objects));
            if (_network.Crossings.Count > 0)
            {
                _network.Version = Math.Max(_network.Version, RoadNetwork.CrossingsVersion);
            }

            if (_network.JunctionEdits.Count > 0 || _network.Crosswalks.Count > 0)
            {
                _network.Version = Math.Max(_network.Version, RoadNetwork.EquipmentVersion);
            }

            if (_network.JunctionEdits.Any(edit => !edit.Signal.IsEmpty)
                || _network.Crosswalks.Any(crosswalk => crosswalk.HasButton))
            {
                _network.Version = Math.Max(_network.Version, RoadNetwork.SignalsVersion);
            }

            EditResult result = EditResult.Done(roadId, changedRoadIds);
            _changedRoadIds.UnionWith(result.ChangedRoadIds);
            return result;
        }

        private void RaiseVersion(int version, Func<Road, bool> isNeeded)
        {
            if (_network.Version < version && _network.Roads.Any(isNeeded))
            {
                _network.Version = version;
            }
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

        /// <summary>点をなくし、使っていた道路の端を、別の点に移す。</summary>
        /// <returns>端を移した道路。</returns>
        private IReadOnlyList<int> ReplaceNode(RoadNode node, RoadNode other)
        {
            Road[] roads = _network.Roads.Where(road => road.Uses(node.Id)).ToArray();
            foreach (Road road in roads)
            {
                road.StartNodeId = road.StartNodeId == node.Id ? other.Id : road.StartNodeId;
                road.EndNodeId = road.EndNodeId == node.Id ? other.Id : road.EndNodeId;
            }

            _network.Nodes.Remove(node);
            _edits.Replaced(node.Id, other.Id);
            return roads.Select(road => road.Id).ToArray();
        }

        private RoadNode FindOrAddNode(Vec3 position)
        {
            RoadNode near = FindNodeAt(position, 0);
            if (near != null)
            {
                return near;
            }

            RoadNode added = AddNode(position);
            AttachToRoad(added);
            return added;
        }

        private RoadNode FindNodeAt(Vec3 position, int exceptId) => _network.Nodes
            .Where(node => node.Id != exceptId && (node.Position - position).Length <= SamePoint)
            .OrderBy(node => (node.Position - position).Length)
            .FirstOrDefault();

        /// <summary>点が、その点を使っていない道路の途中に重なっていれば、そこに付ける。</summary>
        private void AttachToRoad(RoadNode node)
        {
            Vec3 position = node.Position;
            foreach (Road road in _network.Roads.Where(road => !road.Uses(node.Id) && IsNear(road, position)))
            {
                RoadShape shape = RoadShapeBuilder.Build(_network, road, _types);
                if (shape != null)
                {
                    RoadNode placed = node.Clone();
                    if (RoadLocator.TryPlace(placed, road, shape, position, null)
                        && (placed.Position - position).Length <= SamePoint)
                    {
                        node.Position = placed.Position;
                        node.OnRoadId = road.Id;
                        node.OnRoadDistance = placed.OnRoadDistance;
                        break;
                    }
                }
            }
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

        /// <summary>まっすぐで、坂も折れていない角か。なくしても、形は変わらない。</summary>
        private bool IsNeedless(Road road, int index)
        {
            RoadShape shape = RoadShapeBuilder.Build(_network, road, _types);
            SolvedCorner solved = shape?.Plan.Corners.FirstOrDefault(corner => corner.Index == index);
            if (solved == null || Math.Abs(solved.Turn) > FlatTurn)
            {
                return false;
            }

            var others = new HeightLine(shape.Heights.Points
                .Where(point => Math.Abs(point.Distance - solved.MiddleDistance) > SamePoint)
                .Select(point => (point.Distance, point.Height)));
            return Math.Abs(others.At(solved.MiddleDistance) - road.Corners[index].Position.Y) <= SamePoint;
        }

        /// <summary>点に集まる端が、同じ種類で当たり判定の有無も同じ2本だけか。</summary>
        /// <param name="newRoadId">今足した道路。なければ0。</param>
        /// <param name="isAsked">頼まれてまとめるか。自動では、ほかの道路の途中に付いた端をまとめない。</param>
        private bool CanMerge(RoadNode node, Road[] roads, int newRoadId = 0, bool isAsked = false) =>
            (node.OnRoadId == 0 || (isAsked && roads.All(road => road.Id != node.OnRoadId))) && roads.Length == 2 && roads[0].TypeId == roads[1].TypeId
            && roads[0].HasCollider == roads[1].HasCollider
            && roads.All(road => road.StartNodeId != road.EndNodeId) && !IsFoldedBack(node, roads[0], roads[1])
            && !SwapsSides(node, roads, newRoadId);

        /// <summary>
        /// まとめると、引いてあった道路の左右が入れ替わるか。向きが逆の2本では、番号の大きいほうの向きが変わる。
        /// 今足した道路の向きが変わるのはよい。続く道路と、歩道などが同じ側にそろう。
        /// </summary>
        private bool SwapsSides(RoadNode node, Road[] roads, int newRoadId) =>
            (roads[0].EndNodeId == node.Id) == (roads[1].EndNodeId == node.Id)
            && roads.All(road => road.Id != newRoadId)
            && !StandardRoadTypes.OrMissing(_types.Find(roads[0].TypeId)).IsSymmetric;

        /// <summary>1本にできる2本が集まる点なら、1本にまとめる。</summary>
        /// <param name="removed">まとまって消えた道路の番号を足す。</param>
        /// <param name="newRoadId">今足した道路。なければ0。</param>
        /// <returns><paramref name="road"/> か、まとめて残った道路。</returns>
        private Road MergeAt(
            RoadNode node, Road road, List<int> removed, int newRoadId = 0, bool isAsked = false)
        {
            Road[] roads = _network.Roads.Where(r => r.Uses(node.Id)).ToArray();
            if (!CanMerge(node, roads, newRoadId, isAsked))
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
            _crossings.Merged(other.Id, kept.Id);
            _edits.Merged(other.Id, kept.Id, isReversed);
            RoadShape shape = RoadShapeBuilder.Build(_network, kept, _types);
            bool otherKeepsStart = other.StartNodeId == farNodeId;
            var keptMapper = new DistanceMapper(keptShape, shape, false, isAfter, !isAfter);
            var otherMapper = new DistanceMapper(otherShape, shape, isReversed, otherKeepsStart, !otherKeepsStart);
            kept.Ranges = kept.Ranges.Select(keptMapper.Map).Concat(other.Ranges.Select(otherMapper.Map)).ToList();
            kept.Heights = kept.Heights.Select(keptMapper.Map).Concat(other.Heights.Select(otherMapper.Map)).ToList();

            foreach (RoadCrossing crossing in _network.Crossings)
            {
                // 距離は、このあと交わりを移すときに決まる。
                crossing.FirstRoadId = crossing.FirstRoadId == other.Id ? kept.Id : crossing.FirstRoadId;
                crossing.SecondRoadId = crossing.SecondRoadId == other.Id ? kept.Id : crossing.SecondRoadId;
            }

            // 付いている点は、距離だけを直しておく。位置は、このあと道路をたどって直すときに決まる。
            foreach (RoadNode attached in _network.Nodes.Where(n => n.OnRoadId == kept.Id || n.OnRoadId == other.Id))
            {
                DistanceMapper mapper = attached.OnRoadId == kept.Id ? keptMapper : otherMapper;
                attached.OnRoadDistance = mapper.Map(attached.OnRoadDistance);
                attached.OnRoadId = kept.Id;
            }

            foreach (RoadCrosswalk crosswalk in _network.Crosswalks
                .Where(c => c.RoadId == kept.Id || c.RoadId == other.Id))
            {
                DistanceMapper mapper = crosswalk.RoadId == kept.Id ? keptMapper : otherMapper;
                crosswalk.Distance = mapper.Map(crosswalk.Distance);
                crosswalk.RoadId = kept.Id;
            }

            return kept;
        }
    }
}
