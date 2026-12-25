using System;
using System.Collections.Generic;
using System.Linq;

namespace RoadGenerator.Core
{
    /// <summary>まとめて直すために選んだ、道路と点。</summary>
    public sealed class RoadSelection
    {
        private readonly HashSet<int> _roadIds = new HashSet<int>();
        private readonly HashSet<RoadPointId> _points = new HashSet<RoadPointId>();

        // 角は番号で指すので、角の数か道路の向きが変わると、別の角を指してしまう。選んだときの数と始点を覚えておく。
        private readonly Dictionary<int, (int Count, int StartNodeId)> _corners =
            new Dictionary<int, (int Count, int StartNodeId)>();

        // 範囲も番号で指すので、選んだときの数を覚えておく。
        private int _rangeRoadId;
        private int _rangeIndex = -1;
        private int _rangeCount;

        /// <summary>丸ごと選んだ道路。</summary>
        public IReadOnlyCollection<int> RoadIds => _roadIds;

        /// <summary>1つずつ選んだ端と角。</summary>
        public IReadOnlyCollection<RoadPointId> Points => _points;

        /// <summary>選んだ範囲の、<see cref="Road.Ranges"/> での番号。道路を1本だけ選んでいるときに使う。なければ -1。</summary>
        public int RangeIndex => _roadIds.Contains(_rangeRoadId) ? _rangeIndex : -1;

        public int Count => _roadIds.Count + _points.Count;

        public bool IsEmpty => Count == 0;

        public void Clear()
        {
            _roadIds.Clear();
            _points.Clear();
            _corners.Clear();
            _rangeIndex = -1;
        }

        /// <summary>ほかを外して、この点だけを選ぶ。</summary>
        public void Select(RoadNetwork network, RoadPointId point)
        {
            Clear();
            Add(network, point);
        }

        /// <summary>ほかを外して、この道路だけを選ぶ。</summary>
        public void SelectRoad(RoadNetwork network, int roadId)
        {
            Clear();
            ToggleRoad(network, roadId);
        }

        /// <summary>ほかを外して、この道路と、その範囲だけを選ぶ。</summary>
        public void SelectRange(RoadNetwork network, int roadId, int index)
        {
            SelectRoad(network, roadId);
            int count = network.FindRoad(roadId)?.Ranges.Count ?? 0;
            _rangeRoadId = roadId;
            _rangeIndex = index >= 0 && index < count ? index : -1;
            _rangeCount = count;
        }

        /// <summary>選んでいなければ足し、選んでいれば外す。</summary>
        public void Toggle(RoadNetwork network, RoadPointId point)
        {
            _rangeIndex = -1;
            if (!_points.Remove(point))
            {
                Add(network, point);
            }
        }

        /// <summary>選んでいなければ足し、選んでいれば外す。</summary>
        public void ToggleRoad(RoadNetwork network, int roadId)
        {
            _rangeIndex = -1;
            if (!_roadIds.Remove(roadId) && network.FindRoad(roadId) != null)
            {
                _roadIds.Add(roadId);
            }
        }

        /// <summary>中にある端と角を足す。すべての端と角が中にある道路は、道路ごと選ぶ。</summary>
        public void AddInside(RoadNetwork network, Func<Vec3, bool> isInside)
        {
            _rangeIndex = -1;
            var partly = new List<RoadPointId>();
            foreach (Road road in network.Roads)
            {
                RoadPointId[] points = PointsOf(network, road).ToArray();
                RoadPointId[] inside = points.Where(point => isInside(PositionOf(network, point))).ToArray();
                if (points.Length > 0 && inside.Length == points.Length)
                {
                    _roadIds.Add(road.Id);
                }
                else
                {
                    partly.AddRange(inside);
                }
            }

            var covered = new HashSet<RoadPointId>(_roadIds.SelectMany(id => PointsOf(network, network.FindRoad(id))));
            foreach (RoadPointId point in partly.Where(point => !covered.Contains(point)))
            {
                Add(network, point);
            }
        }

        /// <summary>この種類の道路と、その端と角だけを残す。</summary>
        public void KeepType(RoadNetwork network, string typeId)
        {
            _roadIds.RemoveWhere(id => network.FindRoad(id)?.TypeId != typeId);
            _points.RemoveWhere(point => point.IsNode
                ? !network.Roads.Any(road => road.TypeId == typeId && road.Uses(point.NodeId))
                : network.FindRoad(point.RoadId)?.TypeId != typeId);
        }

        /// <summary>その道路の角をすべて外す。端と、道路ごとの選択は残す。</summary>
        public void RemoveCorners(int roadId) =>
            _points.RemoveWhere(point => !point.IsNode && point.RoadId == roadId);

        /// <summary>無くなった道路と点を外す。角の数か始点が変わった道路では、角をすべて外す。範囲の数が変わったら、範囲も外す。</summary>
        public void Prune(RoadNetwork network)
        {
            if (network.FindRoad(_rangeRoadId)?.Ranges.Count != _rangeCount)
            {
                _rangeIndex = -1;
            }

            _roadIds.RemoveWhere(id => network.FindRoad(id) == null);
            _points.RemoveWhere(point => point.IsNode
                ? network.FindNode(point.NodeId) == null
                : !(network.FindRoad(point.RoadId) is Road road) || CornersOf(road) != _corners[point.RoadId]);
        }

        /// <summary>選んだ端と角と、選んだ道路のすべての端と角。同じ点は1回だけ入る。</summary>
        public IReadOnlyCollection<RoadPointId> AllPoints(RoadNetwork network) =>
            new HashSet<RoadPointId>(_points.Concat(
                network.Roads.Where(road => _roadIds.Contains(road.Id)).SelectMany(road => PointsOf(network, road))));

        /// <summary>つかんだものが、選んだものの中にあるか。</summary>
        public bool Contains(RoadNetwork network, RoadGrip grip) => grip.Kind == GripKind.Line
            ? _roadIds.Contains(grip.RoadId)
            : AllPoints(network).Contains(grip.Point);

        private static (int Count, int StartNodeId) CornersOf(Road road) => (road.Corners.Count, road.StartNodeId);

        private static Vec3 PositionOf(RoadNetwork network, RoadPointId point) => point.IsNode
            ? network.FindNode(point.NodeId).Position
            : network.FindRoad(point.RoadId).Corners[point.CornerIndex].Position;

        /// <summary>道路の端と角。端の点が見つからない道路では、角だけ。</summary>
        private static IEnumerable<RoadPointId> PointsOf(RoadNetwork network, Road road) =>
            new[] { road.StartNodeId, road.EndNodeId }.Distinct()
                .Where(id => network.FindNode(id) != null).Select(RoadPointId.Node)
                .Concat(road.Corners.Select((_, index) => RoadPointId.Corner(road.Id, index)));

        private void Add(RoadNetwork network, RoadPointId point)
        {
            if (!point.IsNode)
            {
                Road road = network.FindRoad(point.RoadId);
                if (road == null)
                {
                    return;
                }

                _corners[road.Id] = CornersOf(road);
            }

            _points.Add(point);
        }
    }
}
