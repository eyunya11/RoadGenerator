using System;
using System.Collections.Generic;
using System.Linq;

namespace RoadGenerator.Core
{
    /// <summary>道路網の中の、道路どうしが出会う場所。</summary>
    internal sealed class JunctionPlaces
    {
        /// <summary>これより近い場所は、1つにする（m）。</summary>
        internal const double SamePlace = 0.5;

        private const int FewestEnds = 3;

        private readonly Dictionary<int, List<JunctionPass>> _passes = new Dictionary<int, List<JunctionPass>>();

        public JunctionPlaces(RoadIndex index)
        {
            RoadNetwork network = index.Network;
            Dictionary<int, Road> roads = network.Roads.GroupBy(road => road.Id)
                .ToDictionary(same => same.Key, same => same.First());
            foreach (RoadCrossing crossing in network.Crossings.Where(c => c.IsJunction && c.IsFinite))
            {
                if (roads.ContainsKey(crossing.FirstRoadId) && roads.ContainsKey(crossing.SecondRoadId))
                {
                    var place = new JunctionPlace(crossing.Id, crossing.Position);
                    Add(place, crossing.FirstRoadId, false, crossing.FirstDistance);
                    Add(place, crossing.SecondRoadId, false, crossing.SecondDistance);
                }
            }

            ILookup<int, (int RoadId, bool IsStart)> ends = roads.Values
                .SelectMany(road => new[] { (road.StartNodeId, road.Id, true), (road.EndNodeId, road.Id, false) })
                .ToLookup(end => end.Item1, end => (end.Item2, end.Item3));
            foreach (RoadNode node in network.Nodes.Where(node => node.Position.IsFinite))
            {
                bool isAttached = node.OnRoadId != 0 && roads.ContainsKey(node.OnRoadId);
                if (ends[node.Id].Count() < (isAttached ? 1 : FewestEnds))
                {
                    continue;
                }

                var place = new JunctionPlace(node.Id, node.Position);
                foreach ((int roadId, bool isStart) in ends[node.Id])
                {
                    Add(place, roadId, true, isStart ? 0 : double.PositiveInfinity);
                }

                if (isAttached)
                {
                    Add(place, node.OnRoadId, false, node.OnRoadDistance);
                }
            }

            foreach (List<JunctionPass> passes in _passes.Values)
            {
                passes.Sort((a, b) => a.Distance != b.Distance
                    ? a.Distance.CompareTo(b.Distance)
                    : a.Place.Ids[0].CompareTo(b.Place.Ids[0]));
            }

            JoinSamePlaces();
            foreach (List<JunctionPass> passes in _passes.Values)
            {
                Link(passes, index);
            }
        }

        /// <summary>道路に沿った順。</summary>
        public IReadOnlyList<JunctionPass> On(int roadId) =>
            _passes.TryGetValue(roadId, out List<JunctionPass> passes)
                ? passes
                : (IReadOnlyList<JunctionPass>)Array.Empty<JunctionPass>();

        private void Add(JunctionPlace place, int roadId, bool isEnd, double distance)
        {
            var pass = new JunctionPass(place, roadId, isEnd, distance);
            place.Passes.Add(pass);
            if (!_passes.TryGetValue(roadId, out List<JunctionPass> passes))
            {
                _passes[roadId] = passes = new List<JunctionPass>();
            }

            passes.Add(pass);
        }

        private void JoinSamePlaces()
        {
            foreach (int roadId in _passes.Keys.OrderBy(id => id))
            {
                List<JunctionPass> passes = _passes[roadId];
                for (int i = 1; i < passes.Count; i++)
                {
                    JunctionPlace first = passes[i - 1].Place;
                    JunctionPlace second = passes[i].Place;
                    if (first != second && (first.Position - second.Position).Plan.Length < SamePlace)
                    {
                        first.Absorb(second);
                    }
                }
            }
        }

        /// <summary>同じ場所を続けて通る所を1つにし、隣どうしをつなぐ。</summary>
        private static void Link(List<JunctionPass> passes, RoadIndex index)
        {
            for (int i = 1; i < passes.Count;)
            {
                JunctionPass before = passes[i - 1];
                JunctionPass pass = passes[i];
                bool isSame = before.Place == pass.Place && !(before.IsEnd && pass.IsEnd)
                    && Math.Min(pass.Distance, index.Shape(pass.RoadId)?.Length ?? 0) - before.Distance < 2 * SamePlace;
                if (!isSame)
                {
                    before.Next = pass;
                    pass.Previous = before;
                    i++;
                    continue;
                }

                // 端は、道路が終わる所なので残す。
                JunctionPass dropped = pass.IsEnd ? before : pass;
                dropped.Place.Passes.Remove(dropped);
                passes.Remove(dropped);
                if (dropped == before && i > 1)
                {
                    passes[i - 2].Next = pass;
                    pass.Previous = passes[i - 2];
                }
            }
        }
    }
}
