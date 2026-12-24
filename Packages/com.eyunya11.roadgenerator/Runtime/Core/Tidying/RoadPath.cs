using System;
using System.Collections.Generic;
using System.Linq;

namespace RoadGenerator.Core
{
    /// <summary>まとめて整える、ひと続きの区間。いちばん番号の小さい道路の向きに進む。</summary>
    public sealed class RoadPath
    {
        internal RoadPath(IReadOnlyList<RoadPathPart> parts)
        {
            Parts = parts;
        }

        public IReadOnlyList<RoadPathPart> Parts { get; }

        public double Length => Parts.Sum(part => part.Length);

        /// <summary>どの道路も、端から端まで入っているか。</summary>
        public bool CoversWholeRoads => Parts.All(part => part.IsWhole);

        /// <summary>区間の端が、区間の中の道路に付いているか。端の高さが区間の坂で決まるので、坂を整えられない。</summary>
        internal bool EndsOnItself(RoadNetwork network)
        {
            var inside = new HashSet<int>(Parts.Select(part => part.RoadId));
            return Parts.Any(part =>
            {
                Road road = network.FindRoad(part.RoadId);
                return (part.StartCorner < 0 && inside.Contains(network.FindNode(road.StartNodeId).OnRoadId))
                    || (part.EndCorner < 0 && inside.Contains(network.FindNode(road.EndNodeId).OnRoadId));
            });
        }

        /// <summary>
        /// 選んだものから区間を決める。点を2つだけ選んでいれば、その間。道路だけなら、枝分かれせずにつながっているときの全体。
        /// </summary>
        /// <returns>
        /// 区間にならなければ <see cref="EditError.NoPath"/>。
        /// 途中の継ぎ目がほかの道路に付いていれば <see cref="EditError.AttachedEnd"/>。
        /// </returns>
        public static EditError TryFind(RoadIndex index, RoadSelection selection, out RoadPath path)
        {
            path = null;
            List<RoadPathPart> parts = null;
            if (selection.RoadIds.Count == 0 && selection.Points.Count == 2)
            {
                parts = new RoadPathFinder(index).Between(selection.Points.First(), selection.Points.Last());
            }
            else if (selection.RoadIds.Count > 0 && selection.Points.Count == 0)
            {
                parts = Chain(index, selection.RoadIds);
            }

            if (parts == null)
            {
                return EditError.NoPath;
            }

            if (parts.OrderBy(part => part.RoadId).First().IsReversed)
            {
                parts = Enumerable.Reverse(parts).Select(Turn).ToList();
            }

            for (int i = 1; i < parts.Count; i++)
            {
                if (index.Network.FindNode(JointBefore(index.Network, parts[i])).OnRoadId != 0)
                {
                    return EditError.AttachedEnd;
                }
            }

            path = new RoadPath(parts);
            return EditError.None;
        }

        /// <summary>区間の部分に入るときに通る端。</summary>
        internal static int JointBefore(RoadNetwork network, RoadPathPart part)
        {
            Road road = network.FindRoad(part.RoadId);
            return part.IsReversed ? road.EndNodeId : road.StartNodeId;
        }

        private static RoadPathPart Turn(RoadPathPart part) => new RoadPathPart(
            part.RoadId, !part.IsReversed, part.Start, part.End, part.StartCorner, part.EndCorner);

        /// <summary>選んだ道路を、端から順に並べる。</summary>
        /// <returns>枝分かれしているか、離れているものがあれば null。</returns>
        private static List<RoadPathPart> Chain(RoadIndex index, IReadOnlyCollection<int> roadIds)
        {
            List<Road> left = roadIds.OrderBy(id => id).Select(index.Network.FindRoad).ToList();
            if (left.Any(road => road == null || index.Shape(road.Id) == null))
            {
                return null;
            }

            ILookup<int, Road> ends = left.SelectMany(road => new[] { (road.StartNodeId, road), (road.EndNodeId, road) })
                .ToLookup(end => end.Item1, end => end.road);
            if (ends.Any(node => node.Count() > 2))
            {
                return null;
            }

            // 端がない輪では、どこから始めてもよい。
            int from = ends.Where(node => node.Count() == 1).Select(node => node.Key).DefaultIfEmpty(left[0].StartNodeId)
                .First();
            var parts = new List<RoadPathPart>();
            while (left.Count > 0)
            {
                Road next = left.Find(road => road.Uses(from));
                if (next == null)
                {
                    return null;
                }

                left.Remove(next);
                bool isReversed = next.StartNodeId != from;
                parts.Add(new RoadPathPart(next.Id, isReversed, 0, index.Shape(next.Id).Length, -1, -1));
                from = isReversed ? next.StartNodeId : next.EndNodeId;
            }

            return parts;
        }
    }
}
