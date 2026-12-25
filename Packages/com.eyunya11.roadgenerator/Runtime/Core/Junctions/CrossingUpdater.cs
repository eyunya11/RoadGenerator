using System;
using System.Collections.Generic;
using System.Linq;

namespace RoadGenerator.Core
{
    /// <summary>道路が変わったあとに、交わりを新しい場所へ移し、新しく交わった所を足す。</summary>
    internal sealed class CrossingUpdater
    {
        /// <summary>高さの差がこれ以上なら、立体交差にする（m）。</summary>
        private const double SeparateHeight = 1;

        /// <summary>これより小さい角度では、交差点にしない。</summary>
        internal const double SharpestAngle = 15 * Math.PI / 180;

        private const double SamePlace = 0.01;
        private const double SameHeight = 1e-4;
        private const int Rounds = 8;
        private const double Rounding = 1e-6;

        private readonly RoadNetwork _network;
        private readonly IRoadTypeSource _types;
        private readonly Dictionary<int, int> _merged = new Dictionary<int, int>();
        private RoadNetwork _before;

        public CrossingUpdater(RoadNetwork network, IRoadTypeSource types)
        {
            _network = network;
            _types = types;
            _before = network.Clone();
        }

        /// <summary>2本を1本にまとめたことを伝える。前からの重なりを、残った道路のものとして見分けるため。</summary>
        public void Merged(int removedId, int keptId) => _merged[removedId] = keptId;

        /// <param name="takeId">新しい交わりの番号を決める。</param>
        /// <returns>変わった道路と、交わりが変わった相手の道路。</returns>
        public IReadOnlyCollection<int> Update(IEnumerable<int> changedRoadIds, Func<int> takeId)
        {
            var changed = new SortedSet<int>(changedRoadIds);
            var index = new RoadIndex(_network, _types);
            IReadOnlyList<RoadOverlap> overlaps = OverlapFinder.FindAll(index, changed);

            // 相手の道路がない、壊れた交わりは、読み込んだまま残す。
            RoadCrossing[] crossings = _network.Crossings.Where(crossing =>
                (changed.Contains(crossing.FirstRoadId) || changed.Contains(crossing.SecondRoadId))
                && crossing.IsFinite
                && index.Shape(crossing.FirstRoadId) != null && index.Shape(crossing.SecondRoadId) != null).ToArray();
            (Dictionary<int, RoadOverlap> matched, IReadOnlyList<RoadOverlap> rest) =
                OverlapFinder.Match(crossings, overlaps);
            foreach (RoadCrossing crossing in crossings)
            {
                if (matched.TryGetValue(crossing.Id, out RoadOverlap overlap))
                {
                    Place(crossing, overlap);
                }
                else
                {
                    _network.Crossings.Remove(crossing);
                }
            }

            foreach (RoadOverlap overlap in RemoveEarlier(rest, changed))
            {
                Add(overlap, takeId());
            }

            HashSet<int> crossed = RoadNetworkDiff.ChangedByCrossings(_before, _network);
            changed.UnionWith(crossed);
            changed.UnionWith(MatchHeights(changed, crossed));
            _before = _network.Clone();
            _merged.Clear();
            return changed;
        }

        /// <param name="angle">交わる角度のうち、小さいほう。</param>
        /// <param name="gap">2本の道路の、高さの差。</param>
        public static CrossingKind KindOf(double angle, double gap) =>
            angle < SharpestAngle ? CrossingKind.TooSharp
            : Math.Abs(gap) >= SeparateHeight - Rounding ? CrossingKind.Separate
            : CrossingKind.Junction;

        public void Add(RoadOverlap overlap, int id)
        {
            var crossing = new RoadCrossing { Id = id };
            Place(crossing, overlap);
            _network.Crossings.Add(crossing);
        }

        /// <summary>主の道路の高さを交わりに書き、変わった道路に付いた枝道も動かす。変わらなくなるまで繰り返す。</summary>
        /// <param name="edited">高さが変わったかもしれない道路。</param>
        /// <param name="crossed">交わりが変わった道路。</param>
        /// <returns>高さが変わった道路と、付いてきた道路。</returns>
        private ISet<int> MatchHeights(IEnumerable<int> edited, IEnumerable<int> crossed)
        {
            var changed = new SortedSet<int>();
            var remaining = new HashSet<int>(edited);
            var moved = new HashSet<int>(crossed.Where(id => _network.FindRoad(id) != null));
            for (int round = 0; round < Rounds; round++)
            {
                moved.UnionWith(MatchOnce(remaining));
                if (moved.Count == 0)
                {
                    break;
                }

                remaining = new HashSet<int>(new RoadPropagation(_network, _types).Run(moved));
                changed.UnionWith(remaining);
                moved.Clear();
            }

            return changed;
        }

        /// <param name="remaining">高さが変わったかもしれない道路。</param>
        /// <returns>交わりの高さが変わった道路。</returns>
        private IReadOnlyCollection<int> MatchOnce(ISet<int> remaining)
        {
            var index = new RoadIndex(_network, _types);
            var moved = new HashSet<int>();
            var junctions =
                from crossing in _network.Crossings
                where crossing.IsJunction && index.Shape(crossing.FirstRoadId) != null
                    && index.Shape(crossing.SecondRoadId) != null
                let isFirst = MainRoad.IsFirstMain(_network, crossing, _types)
                let mainId = isFirst ? crossing.FirstRoadId : crossing.SecondRoadId
                orderby MainRoad.WidthOf(_network, mainId, _types) descending, mainId, crossing.Id
                select (crossing, isFirst, mainId);

            // 主になる順に見るので、合わせた高さが、その先の道路へ1回で伝わる。
            foreach ((RoadCrossing crossing, bool isFirst, int mainId) in junctions.ToArray())
            {
                if (!remaining.Contains(mainId) && !moved.Contains(mainId))
                {
                    continue;
                }

                double height = index.Shape(mainId).Heights.HeightAt(
                    isFirst ? crossing.FirstDistance : crossing.SecondDistance);
                if (Math.Abs(height - crossing.Position.Y) > SameHeight)
                {
                    int otherId = isFirst ? crossing.SecondRoadId : crossing.FirstRoadId;
                    crossing.Position = new Vec3(crossing.Position.Plan, height);
                    index.Refresh(new[] { otherId });
                    moved.Add(otherId);
                }
            }

            return moved;
        }

        /// <summary>編集の前から重なっていた所を除く。</summary>
        private IReadOnlyList<RoadOverlap> RemoveEarlier(IReadOnlyList<RoadOverlap> overlaps, IEnumerable<int> changed)
        {
            if (overlaps.Count == 0)
            {
                return overlaps;
            }

            var index = new RoadIndex(_before, _types);
            List<RoadOverlap> earlier = OverlapFinder.Find(
                index, changed.Concat(overlaps.SelectMany(o => new[] { o.FirstRoadId, o.SecondRoadId }))).ToList();
            var added = new List<RoadOverlap>(overlaps);

            // 分けたりまとめたりすると、同じ場所の重なりでも、道路の番号が変わる。
            Remove((a, b) => (a.Meeting.Position - b.Meeting.Position).Length <= SamePlace);
            Remove((a, b) => b.IsSamePair(Current(a.FirstRoadId), Current(a.SecondRoadId)));

            // 端でつながった道路の、つなぎ目を越えて動いた重なり。
            Remove((a, b) => IsNextPair(Current(a.FirstRoadId), Current(a.SecondRoadId), b));
            return added;

            int Current(int id)
            {
                while (_merged.TryGetValue(id, out int kept))
                {
                    id = kept;
                }

                return id;
            }

            void Remove(Func<RoadOverlap, RoadOverlap, bool> isSame)
            {
                var pairs = (
                    from old in earlier
                    from overlap in added
                    where isSame(old, overlap)
                    orderby (old.Meeting.Position - overlap.Meeting.Position).Length
                    select (old, overlap)).ToArray();
                foreach ((RoadOverlap old, RoadOverlap overlap) in pairs)
                {
                    if (earlier.Contains(old) && added.Remove(overlap))
                    {
                        earlier.Remove(old);
                    }
                }
            }
        }

        /// <summary>片方の道路が同じで、もう片方が、端でつながった隣の道路か。</summary>
        private bool IsNextPair(int first, int second, RoadOverlap overlap) =>
            (first == overlap.FirstRoadId && SharesEnd(second, overlap.SecondRoadId))
            || (first == overlap.SecondRoadId && SharesEnd(second, overlap.FirstRoadId))
            || (second == overlap.FirstRoadId && SharesEnd(first, overlap.SecondRoadId))
            || (second == overlap.SecondRoadId && SharesEnd(first, overlap.FirstRoadId));

        private bool SharesEnd(int firstId, int secondId)
        {
            Road first = _network.FindRoad(firstId);
            Road second = _network.FindRoad(secondId);
            return first != null && second != null
                && (first.Uses(second.StartNodeId) || first.Uses(second.EndNodeId));
        }

        private void Place(RoadCrossing crossing, RoadOverlap overlap)
        {
            RoadMeeting meeting = overlap.Meeting;
            crossing.FirstRoadId = overlap.FirstRoadId;
            crossing.FirstDistance = meeting.FirstDistance;
            crossing.SecondRoadId = overlap.SecondRoadId;
            crossing.SecondDistance = meeting.SecondDistance;
            double first = HeightOf(crossing.FirstRoadId, meeting.FirstDistance);
            double second = HeightOf(crossing.SecondRoadId, meeting.SecondDistance);
            crossing.Kind = KindOf(meeting.Angle, first - second);

            // 前からの交わりの高さは、変わったかどうかを、あとで比べる。
            bool isNew = _network.FindCrossing(crossing.Id) == null;
            crossing.Position = new Vec3(
                meeting.Position,
                !isNew ? crossing.Position.Y : MainRoad.IsFirstMain(_network, crossing, _types) ? first : second);

            double HeightOf(int roadId, double distance) =>
                RoadShapeBuilder.Build(_network, _network.FindRoad(roadId), _types, false).Heights.HeightAt(distance);
        }
    }
}
