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
        private const double SharpestAngle = 15 * Math.PI / 180;

        private const double SamePlace = 0.01;
        private const double Rounding = 1e-6;

        private readonly RoadNetwork _network;
        private readonly IRoadTypeSource _types;
        private RoadNetwork _before;

        public CrossingUpdater(RoadNetwork network, IRoadTypeSource types)
        {
            _network = network;
            _types = types;
            _before = network.Clone();
        }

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
                    Place(crossing, overlap, index);
                }
                else
                {
                    _network.Crossings.Remove(crossing);
                }
            }

            foreach (RoadOverlap overlap in RemoveEarlier(rest, changed))
            {
                Add(overlap, index, takeId());
            }

            changed.UnionWith(RoadNetworkDiff.ChangedByCrossings(_before, _network));
            _before = _network.Clone();
            return changed;
        }

        public void Add(RoadOverlap overlap, RoadIndex index, int id)
        {
            var crossing = new RoadCrossing { Id = id };
            Place(crossing, overlap, index);
            _network.Crossings.Add(crossing);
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
            Remove((a, b) => a.IsSamePair(b.FirstRoadId, b.SecondRoadId));
            return added;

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

        private void Place(RoadCrossing crossing, RoadOverlap overlap, RoadIndex index)
        {
            RoadMeeting meeting = overlap.Meeting;
            crossing.FirstRoadId = overlap.FirstRoadId;
            crossing.FirstDistance = meeting.FirstDistance;
            crossing.SecondRoadId = overlap.SecondRoadId;
            crossing.SecondDistance = meeting.SecondDistance;
            double first = index.Shape(crossing.FirstRoadId).Heights.HeightAt(meeting.FirstDistance);
            double second = index.Shape(crossing.SecondRoadId).Heights.HeightAt(meeting.SecondDistance);
            crossing.Kind = meeting.Angle < SharpestAngle ? CrossingKind.TooSharp
                : Math.Abs(first - second) >= SeparateHeight - Rounding ? CrossingKind.Separate
                : CrossingKind.Junction;
            crossing.Position = new Vec3(
                meeting.Position, MainRoad.IsFirstMain(_network, crossing, _types) ? first : second);
        }
    }
}
