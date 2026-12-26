using System;
using System.Collections.Generic;
using System.Linq;

namespace RoadGenerator.Core
{
    /// <summary>交差点に入る車線から、どの車線へ行けるかを決める。</summary>
    public static class JunctionLanes
    {
        /// <summary>同じ番の口がないとき、一直線からこの角度までなら、まっすぐとみなす。</summary>
        private const double MostBend = 45 * Math.PI / 180;

        /// <returns>入る口、入る車線の順。Uターンは入らない。</returns>
        public static IReadOnlyList<LaneLink> Find(Junction junction)
        {
            JunctionOutline outline = junction.Outline;
            IReadOnlyList<JunctionArm> arms = outline.Mouths;
            List<int[]> groups = MouthGroups.Find(outline);
            bool keepsMedian = !junction.CutsMedian
                && groups[0].All(mouth => arms[mouth].Road.LayoutAt(outline.MouthDistance(arms[mouth])).Median != null);
            var ground = JunctionGround.OfRoadway(new JunctionParts(junction, MeshQuality.Collision));
            var links = new List<LaneLink>();
            for (int from = 0; from < arms.Count; from++)
            {
                IReadOnlyList<(double Left, double Right)> lanes = EntryLanesOf(from);
                (int Mouth, LaneTurn Turn)[] targets = TargetsOf(from).ToArray();
                for (int lane = 0; lane < lanes.Count; lane++)
                {
                    foreach ((int to, LaneTurn turn) in targets.Where(target => TurnsOf(lane, lanes.Count, targets)
                        .Contains(target.Turn)))
                    {
                        IReadOnlyList<(double Left, double Right)> exits = junction.Mouths[to].Layout.ExitLanes;
                        int exit = turn == LaneTurn.Right
                            ? Math.Max(0, exits.Count - lanes.Count + lane)
                            : Math.Min(exits.Count - 1, lane);
                        links.Add(new LaneLink(from, lane, to, exit, turn, LanePath.Create(
                            outline, ground, arms[from], MiddleOf(lanes[lane]), arms[to], MiddleOf(exits[exit]))));
                    }
                }
            }

            return links;

            // 進む向きに見て、左から順に並べる。
            IReadOnlyList<(double Left, double Right)> EntryLanesOf(int mouth)
            {
                IReadOnlyList<(double Left, double Right)> lanes = junction.Mouths[mouth].Layout.EntryLanes;
                return arms[mouth].Sign > 0 ? lanes.Reverse().ToArray() : lanes;
            }

            IEnumerable<(int Mouth, LaneTurn Turn)> TargetsOf(int from)
            {
                int straight = FindStraight(arms, groups, from);
                bool isPassed = false;
                for (int step = 1; step < arms.Count; step++)
                {
                    int to = (from + step) % arms.Count;
                    if (junction.Mouths[to].Layout.ExitLanes.Count > 0)
                    {
                        yield return (to, to == straight ? LaneTurn.Straight
                            : straight >= 0 ? (isPassed ? LaneTurn.Right : LaneTurn.Left)
                            : MouthGroups.IsOnLeft(arms[from], arms[to]) ? LaneTurn.Left
                            : LaneTurn.Right);
                    }

                    isPassed |= to == straight;
                    if (keepsMedian && groups[0].Contains(to))
                    {
                        // 中央分離帯の向こうへは行けない。
                        yield break;
                    }
                }
            }
        }

        /// <returns>まっすぐ先の口。なければ -1。</returns>
        private static int FindStraight(IReadOnlyList<JunctionArm> arms, IEnumerable<int[]> groups, int from)
        {
            int[] group = groups.First(mouths => mouths.Contains(from));
            return group.Length > 1
                ? group.First(mouth => mouth != from)
                : Enumerable.Range(0, arms.Count)
                    .Where(mouth => mouth != from && MouthGroups.OffStraight(arms[from], arms[mouth]) <= MostBend)
                    .OrderBy(mouth => MouthGroups.OffStraight(arms[from], arms[mouth])).DefaultIfEmpty(-1).First();
        }

        /// <summary>車線から進める向き。</summary>
        private static IEnumerable<LaneTurn> TurnsOf(int lane, int count, (int Mouth, LaneTurn Turn)[] targets)
        {
            bool isFirst = lane == 0;
            bool isLast = lane == count - 1;
            if (Has(LaneTurn.Straight))
            {
                yield return LaneTurn.Straight;
                if (isFirst)
                {
                    yield return LaneTurn.Left;
                }

                if (isLast)
                {
                    yield return LaneTurn.Right;
                }

                yield break;
            }

            if (Has(LaneTurn.Left) && (!isLast || count == 1 || !Has(LaneTurn.Right)))
            {
                yield return LaneTurn.Left;
            }

            if (Has(LaneTurn.Right) && (isLast || !Has(LaneTurn.Left)))
            {
                yield return LaneTurn.Right;
            }

            bool Has(LaneTurn turn) => targets.Any(target => target.Turn == turn);
        }

        private static double MiddleOf((double Left, double Right) lane) => (lane.Left + lane.Right) / 2;
    }
}
