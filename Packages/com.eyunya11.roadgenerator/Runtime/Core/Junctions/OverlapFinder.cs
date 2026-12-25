using System.Collections.Generic;
using System.Linq;

namespace RoadGenerator.Core
{
    /// <summary>前からあった重なりを探す。</summary>
    public static class OverlapFinder
    {
        /// <param name="roadIds">この道路の重なりだけを探す。</param>
        /// <returns>道路の番号の順。</returns>
        public static IReadOnlyList<RoadOverlap> Find(RoadIndex index, IEnumerable<int> roadIds) =>
            Match(index.Network.Crossings, FindAll(index, roadIds)).Left;

        /// <summary>記録があるものも含めて、交わっている所をすべて探す。</summary>
        internal static IReadOnlyList<RoadOverlap> FindAll(RoadIndex index, IEnumerable<int> roadIds)
        {
            var found = new List<RoadOverlap>();
            var ids = new SortedSet<int>(roadIds.Where(id => index.Network.FindRoad(id) != null));
            foreach (int id in ids)
            {
                foreach (int other in index.Near(id).Where(other => other >= id || !ids.Contains(other)))
                {
                    int first = id < other ? id : other;
                    int second = id < other ? other : id;
                    found.AddRange(MeetingFinder.Find(index, first, second)
                        .Select(meeting => new RoadOverlap(first, second, meeting)));
                }
            }

            return found.OrderBy(overlap => overlap.FirstRoadId).ThenBy(overlap => overlap.SecondRoadId)
                .ThenBy(overlap => overlap.Meeting.FirstDistance).ToArray();
        }

        /// <summary>記録のある交わりを、同じ2本が交わる所に、近い順で割り当てる。</summary>
        /// <returns>割り当てたものと、残った所。</returns>
        internal static (Dictionary<int, RoadOverlap> Matched, IReadOnlyList<RoadOverlap> Left) Match(
            IEnumerable<RoadCrossing> crossings, IReadOnlyList<RoadOverlap> overlaps)
        {
            var matched = new Dictionary<int, RoadOverlap>();
            var rest = new List<RoadOverlap>(overlaps);
            var pairs =
                from crossing in crossings
                from overlap in overlaps
                where overlap.IsSamePair(crossing.FirstRoadId, crossing.SecondRoadId)
                orderby (overlap.Meeting.Position - crossing.Position.Plan).Length, crossing.Id
                select (crossing.Id, Overlap: overlap);
            foreach ((int id, RoadOverlap overlap) in pairs)
            {
                if (!matched.ContainsKey(id) && rest.Remove(overlap))
                {
                    matched[id] = overlap;
                }
            }

            return (matched, rest);
        }
    }
}
