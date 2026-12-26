using System;
using System.Collections.Generic;
using System.Linq;

namespace RoadGenerator.Core
{
    /// <summary>
    /// 道路の形を覚えておき、指した道路を探す。道路網が変わったら <see cref="Refresh"/> を呼ぶ。
    /// 種類が変わったら、作り直す。
    /// </summary>
    public sealed class RoadIndex
    {
        private const double CurveError = 0.1;

        private readonly IRoadTypeSource _types;
        private readonly Dictionary<int, Entry> _entries = new Dictionary<int, Entry>();

        // 重なりを調べ直す道路。
        private readonly HashSet<int> _staleOverlaps = new HashSet<int>();

        // 一度も調べていなければ null。
        private IReadOnlyList<RoadOverlap> _overlaps;

        // 端と角を囲む四角。形を計算する前に、遠い道路を除くために使う。
        private Dictionary<int, (Vec2 Min, Vec2 Max)> _boxes;

        public RoadIndex(RoadNetwork network, IRoadTypeSource types)
        {
            Network = network;
            _types = types;
            JunctionCache = new JunctionCache(this);
        }

        public RoadNetwork Network { get; }

        internal IRoadTypeSource Types => _types;

        internal JunctionCache JunctionCache { get; }

        /// <returns>道路がないか、形を作れなければ null。</returns>
        public RoadShape Shape(int roadId) => Find(roadId)?.Shape;

        /// <summary>中心線から端までの幅。左右で違えば広いほう。形を作れなければ0。</summary>
        public double HalfWidth(int roadId) => Find(roadId)?.HalfWidth ?? 0;

        /// <summary>
        /// 前からあった重なりのうち、交差点にできる所。道路の番号の順。高さが違う所と、角度が小さすぎる所は入らない。
        /// </summary>
        public IReadOnlyList<RoadOverlap> Overlaps
        {
            get
            {
                if (_overlaps == null || _staleOverlaps.Count > 0)
                {
                    IEnumerable<RoadOverlap> kept = (_overlaps ?? Array.Empty<RoadOverlap>()).Where(overlap =>
                        !_staleOverlaps.Contains(overlap.FirstRoadId) && !_staleOverlaps.Contains(overlap.SecondRoadId));
                    IEnumerable<int> remaining = _overlaps == null ? RoadIds() : _staleOverlaps;
                    _overlaps = OverlapFinder.Find(this, remaining).Where(CanBeJunction).Concat(kept)
                        .OrderBy(overlap => overlap.FirstRoadId).ThenBy(overlap => overlap.SecondRoadId)
                        .ThenBy(overlap => overlap.Meeting.FirstDistance).ToArray();
                    _staleOverlaps.Clear();
                }

                return _overlaps;
            }
        }

        /// <summary>この道路に関わる交差点。番号の順。</summary>
        public IReadOnlyList<Junction> JunctionsOf(int roadId) => JunctionCache.On(roadId);

        /// <summary>この点か交わりを含む交差点。なければ null。</summary>
        public Junction JunctionAt(int placeId) => Network.RoadsAt(placeId).SelectMany(JunctionsOf)
            .FirstOrDefault(junction => junction.PlaceIds.Contains(placeId));

        /// <summary>交差点に入るので、道路のメッシュを作らない区間。始点から順。</summary>
        public IReadOnlyList<RoadGap> GapsOf(int roadId) =>
            JunctionsOf(roadId).SelectMany(junction => junction.Gaps).Where(item => item.RoadId == roadId)
                .Select(item => item.Gap).OrderBy(gap => gap.Start).ToArray();

        /// <summary>交差点と、途中の横断歩道から決まる、道路のメッシュへの注文。形を作れなければ、何もないもの。</summary>
        public RoadExtras ExtrasOf(int roadId) => RoadExtrasFinder.Find(this, roadId);

        /// <summary>指定した道路を忘れ、次に使うときに計算し直す。</summary>
        public void Refresh(IEnumerable<int> changedRoadIds)
        {
            int[] ids = changedRoadIds.ToArray();
            JunctionCache.Refresh(ids);
            _boxes = null;
            _staleOverlaps.UnionWith(ids);
            foreach (int id in ids)
            {
                _entries.Remove(id);
            }
        }

        /// <summary>上から見て近くにあるかもしれない道路。中心線を囲む四角で大まかに選ぶ。</summary>
        public IEnumerable<int> Near(Vec2 position, double reach) =>
            from id in RoadIds()
            let entry = Find(id)
            where entry != null && entry.IsNear(position, reach)
            select id;

        /// <summary>上から見て、中心線が交わるかもしれない道路。自分も入る。</summary>
        internal IEnumerable<int> Near(int roadId)
        {
            _boxes ??= FindBoxes();
            return _boxes.TryGetValue(roadId, out (Vec2 Min, Vec2 Max) box)
                ? RoadIds().Where(id => _boxes.TryGetValue(id, out (Vec2 Min, Vec2 Max) other) && IsTouching(box, other))
                : Enumerable.Empty<int>();
        }

        /// <summary>光線が当たる、いちばん手前の道路を探す。</summary>
        public bool TryPick(Ray3 ray, out RoadHit hit) => TryPick(ray, Array.Empty<int>(), out hit);

        /// <param name="ignoredRoadIds">ないものとして扱う道路。</param>
        internal bool TryPick(Ray3 ray, IReadOnlyCollection<int> ignoredRoadIds, out RoadHit hit)
        {
            hit = default;
            double nearest = double.PositiveInfinity;
            foreach (int id in RoadIds().Where(id => !ignoredRoadIds.Contains(id)))
            {
                Entry entry = Find(id);
                if (entry != null && entry.TryPick(ray, ref nearest, out double distance))
                {
                    hit = new RoadHit(id, distance, entry.Shape.PointAt(distance).Position, nearest);
                }
            }

            return !double.IsPositiveInfinity(nearest);
        }

        /// <summary>中心線を細かく分けた距離。となり合う距離の間では、ほぼまっすぐ。</summary>
        internal IReadOnlyList<double> Samples(int roadId) => Find(roadId)?.Distances ?? Array.Empty<double>();

        private bool CanBeJunction(RoadOverlap overlap) => CrossingUpdater.KindOf(
            overlap.Meeting.Angle,
            Shape(overlap.FirstRoadId).Heights.HeightAt(overlap.Meeting.FirstDistance)
                - Shape(overlap.SecondRoadId).Heights.HeightAt(overlap.Meeting.SecondDistance)) == CrossingKind.Junction;

        private IEnumerable<int> RoadIds() => Network.Roads.Select(road => road.Id).Distinct();

        private Dictionary<int, (Vec2 Min, Vec2 Max)> FindBoxes()
        {
            Dictionary<int, RoadNode> nodes = Network.Nodes.GroupBy(node => node.Id)
                .ToDictionary(same => same.Key, same => same.First());
            var boxes = new Dictionary<int, (Vec2 Min, Vec2 Max)>();
            foreach (Road road in Network.Roads.Where(road => !boxes.ContainsKey(road.Id)))
            {
                if (nodes.TryGetValue(road.StartNodeId, out RoadNode start)
                    && nodes.TryGetValue(road.EndNodeId, out RoadNode end))
                {
                    Vec3[] points = road.Corners.Select(corner => corner.Position)
                        .Append(start.Position).Append(end.Position).ToArray();
                    boxes[road.Id] = (
                        new Vec2(points.Min(p => p.X), points.Min(p => p.Z)),
                        new Vec2(points.Max(p => p.X), points.Max(p => p.Z)));
                }
            }

            return boxes;
        }

        private static bool IsTouching((Vec2 Min, Vec2 Max) a, (Vec2 Min, Vec2 Max) b) =>
            a.Min.X <= b.Max.X && b.Min.X <= a.Max.X && a.Min.Z <= b.Max.Z && b.Min.Z <= a.Max.Z;

        private Entry Find(int roadId)
        {
            if (!_entries.TryGetValue(roadId, out Entry entry))
            {
                Road road = Network.FindRoad(roadId);
                RoadShape shape = road == null ? null : RoadShapeBuilder.Build(Network, road, _types);
                entry = shape == null ? null : new Entry(shape, StandardRoadTypes.OrMissing(_types.Find(road.TypeId)));
                _entries[roadId] = entry;
            }

            return entry;
        }

        private sealed class Entry
        {
            private readonly Vec3[] _left;
            private readonly Vec3[] _right;
            private readonly Vec2 _min;
            private readonly Vec2 _max;

            public Entry(RoadShape shape, RoadType type)
            {
                SectionLayout layout = SectionLayout.Build(type.SectionFor(RoadForm.Auto), false);
                Shape = shape;
                HalfWidth = Math.Max(layout.LeftWidth, layout.RightWidth);
                Distances = RoadSampler.Sample(
                    shape, CurveError, layout.LeftWidth, layout.RightWidth, Array.Empty<double>());
                RoadPoint[] points = Distances.Select(shape.PointAt).ToArray();
                _left = points.Select(point => RoadSampler.Edge(point, layout.LeftWidth)).ToArray();
                _right = points.Select(point => RoadSampler.Edge(point, -layout.RightWidth)).ToArray();
                _min = new Vec2(points.Min(p => p.Position.X), points.Min(p => p.Position.Z));
                _max = new Vec2(points.Max(p => p.Position.X), points.Max(p => p.Position.Z));
            }

            public RoadShape Shape { get; }

            public double HalfWidth { get; }

            public double[] Distances { get; }

            public bool IsNear(Vec2 position, double reach) =>
                _min.X - reach <= position.X && position.X <= _max.X + reach
                && _min.Z - reach <= position.Z && position.Z <= _max.Z + reach;

            /// <param name="nearest">今までに見つかった中で、いちばん手前。もっと手前に当たれば書き換える。</param>
            public bool TryPick(Ray3 ray, ref double nearest, out double distance)
            {
                distance = 0;
                bool isFound = false;
                for (int i = 1; i < Distances.Length; i++)
                {
                    if (TryHit(ray, _left[i - 1], _right[i - 1], _left[i], ref nearest)
                        | TryHit(ray, _right[i - 1], _right[i], _left[i], ref nearest))
                    {
                        isFound = true;
                        Vec2 start = Shape.Plan.PointAt(Distances[i - 1]).Position;
                        Vec2 line = Shape.Plan.PointAt(Distances[i]).Position - start;
                        double along = Vec2.Dot(ray.PointAt(nearest).Plan - start, line) / Vec2.Dot(line, line);
                        distance = Distances[i - 1]
                            + (Distances[i] - Distances[i - 1]) * Math.Max(0, Math.Min(1, along));
                    }
                }

                return isFound;
            }

            /// <summary>光線と三角形の交点を求める。面の裏からも当たる。</summary>
            private static bool TryHit(Ray3 ray, Vec3 a, Vec3 b, Vec3 c, ref double nearest)
            {
                const double Edge = 1e-9;
                Vec3 ab = b - a;
                Vec3 ac = c - a;
                Vec3 cross = Vec3.Cross(ray.Direction, ac);
                double scale = Vec3.Dot(ab, cross);
                Vec3 toOrigin = ray.Origin - a;
                double u = Vec3.Dot(toOrigin, cross) / scale;
                Vec3 other = Vec3.Cross(toOrigin, ab);
                double v = Vec3.Dot(ray.Direction, other) / scale;
                double distance = Vec3.Dot(ac, other) / scale;

                // 面が光線と平行なら scale は0になり、どの比較も false になる。
                if (u >= -Edge && v >= -Edge && u + v <= 1 + Edge && distance >= 0 && distance < nearest)
                {
                    nearest = distance;
                    return true;
                }

                return false;
            }
        }
    }
}
