using System;
using System.Collections.Generic;
using System.Linq;

namespace RoadGenerator.Core
{
    /// <summary>道路が出会う場所から、交差点を求める。口の範囲が重なる場所は、1つの交差点にまとめる。</summary>
    public static class JunctionFinder
    {
        /// <summary>2つの交差点の間に残る道路が、これより短ければまとめる（m）。</summary>
        private const double ShortestRoad = 0.5;

        /// <summary>指定した道路に関わる交差点。</summary>
        /// <returns>番号の順。</returns>
        public static IReadOnlyList<Junction> Find(RoadIndex index, IEnumerable<int> roadIds)
        {
            JunctionCache cache = index.JunctionCache;
            var wanted = new HashSet<int>(roadIds);
            HashSet<JunctionPlace> starts = wanted.OrderBy(id => id)
                .SelectMany(id => cache.Places.On(id)).Select(pass => pass.Place).ToHashSet();

            // まとまる相手だけを調べれば足りる。まとまったら、その隣まで広げて調べ直す。
            var known = new HashSet<JunctionPlace>(starts);
            while (true)
            {
                List<Cluster> clusters = Merge(known, cache);
                Cluster[] found = clusters.Where(cluster => cluster.Places.Overlaps(starts)).ToArray();
                int count = known.Count;
                foreach (JunctionPlace place in found.SelectMany(cluster => cluster.Places).ToArray())
                {
                    foreach (JunctionPlace neighbour in place.Neighbours)
                    {
                        known.Add(neighbour);
                        known.UnionWith(neighbour.Neighbours);
                    }
                }

                if (known.Count == count)
                {
                    FitTexts(found, clusters, index.Network);
                    return found.Select(cluster => cluster.Solved.Junction)
                        .Where(junction => junction != null && junction.RoadIds.Any(wanted.Contains))
                        .OrderBy(junction => junction.Id).ToArray();
                }
            }
        }

        /// <summary>「止まれ」の文字が、途中の横断歩道か隣の交差点の口までに入らなければ、書くのをやめる。</summary>
        private static void FitTexts(
            IEnumerable<Cluster> found, IReadOnlyCollection<Cluster> clusters, RoadNetwork network)
        {
            foreach (Cluster cluster in found)
            {
                foreach (JunctionArm mouth in cluster.Solved.Mouths)
                {
                    // ほかの交差点に隠れる横断歩道は、その口より遠いので、結果を変えない。
                    double start = cluster.Solved.MouthDistance(mouth);
                    foreach (PlacedCrosswalk crosswalk in PlacedCrosswalk.FindOn(
                        network, mouth.Road, Array.Empty<RoadGap>()).Where(crosswalk => crosswalk.IsVisible))
                    {
                        double end = mouth.Sign > 0 ? crosswalk.ClearStart : crosswalk.ClearEnd;
                        if ((end - start) * mouth.Sign >= 0)
                        {
                            cluster.Solved.LayoutOf(mouth).FitText(end);
                        }
                    }
                }

                foreach (JunctionArm mouth in cluster.Solved.Mouths.Where(mouth => mouth.Next != null))
                {
                    Cluster other = clusters.FirstOrDefault(item => item.Places.Contains(mouth.Next.Place));
                    JunctionArm facing = other?.Solved.Mouths.FirstOrDefault(
                        arm => arm.Pass == mouth.Next && arm.Sign == -mouth.Sign);
                    if (facing != null)
                    {
                        double end = other.Solved.MouthDistance(facing);
                        MouthLayout layout = cluster.Solved.LayoutOf(mouth);
                        layout.FitText(layout.SharesTextLane(other.Solved.LayoutOf(facing))
                            ? (cluster.Solved.MouthDistance(mouth) + end) / 2 : end);
                    }
                }
            }
        }

        private static List<Cluster> Merge(IEnumerable<JunctionPlace> places, JunctionCache cache)
        {
            var clusters = places.OrderBy(place => place.Ids[0])
                .Select(place => new Cluster(new[] { place }, Array.Empty<JunctionPass>(), cache)).ToList();
            Dictionary<JunctionPlace, Cluster> owners =
                clusters.ToDictionary(cluster => cluster.Places.Single(), cluster => cluster);
            var remaining = new Queue<Cluster>(clusters);
            while (remaining.Count > 0)
            {
                Cluster cluster = remaining.Dequeue();
                if (!clusters.Contains(cluster) || !TryFindOverlap(cluster, owners, out JunctionPass link, out Cluster other))
                {
                    continue;
                }

                var merged = new Cluster(
                    cluster.Places.Union(other.Places), cluster.Links.Union(other.Links).Append(link), cache);
                clusters.Remove(cluster);
                clusters.Remove(other);
                clusters.Add(merged);
                foreach (JunctionPlace place in merged.Places)
                {
                    owners[place] = merged;
                }

                remaining.Enqueue(merged);
            }

            return clusters;
        }

        /// <summary>隣の場所の口と重なる口を探す。</summary>
        /// <param name="link">間の道路の、始点側の場所。</param>
        private static bool TryFindOverlap(
            Cluster cluster, IReadOnlyDictionary<JunctionPlace, Cluster> owners, out JunctionPass link,
            out Cluster other)
        {
            foreach (JunctionArm mouth in cluster.Solved.Mouths)
            {
                JunctionPass next = mouth.Next;
                if (next == null || !owners.TryGetValue(next.Place, out other))
                {
                    continue;
                }

                JunctionArm facing = other.Solved.Mouths.FirstOrDefault(
                    arm => arm.Pass == next && arm.Sign == -mouth.Sign);
                double far = facing == null ? mouth.DistanceOf(next) : other.Solved.MouthDistance(facing);
                if ((far - cluster.Solved.MouthDistance(mouth)) * mouth.Sign < ShortestRoad)
                {
                    link = mouth.Sign > 0 ? mouth.Pass : next;
                    return true;
                }
            }

            link = null;
            other = null;
            return false;
        }

        /// <summary>1つの交差点になる場所。</summary>
        private sealed class Cluster
        {
            public Cluster(IEnumerable<JunctionPlace> places, IEnumerable<JunctionPass> links, JunctionCache cache)
            {
                Places = places.ToHashSet();
                Links = links.ToHashSet();
                Solved = cache.Solve(Places, Links);
            }

            public HashSet<JunctionPlace> Places { get; }

            /// <summary>中に入った道路。始点側の場所で表す。</summary>
            public HashSet<JunctionPass> Links { get; }

            public SolvedJunction Solved { get; }
        }
    }
}
