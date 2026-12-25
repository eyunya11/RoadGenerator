using System;
using System.Collections.Generic;
using System.Linq;

namespace RoadGenerator.Core
{
    /// <summary>計算した交差点を覚えておく。道路が変わったら、その道路に関わる分だけ忘れる。</summary>
    internal sealed class JunctionCache
    {
        private readonly RoadIndex _index;
        private readonly Dictionary<int, JunctionRoad> _roads = new Dictionary<int, JunctionRoad>();
        private readonly Dictionary<string, SolvedJunction> _solved = new Dictionary<string, SolvedJunction>();
        private readonly Dictionary<int, IReadOnlyList<Junction>> _junctions =
            new Dictionary<int, IReadOnlyList<Junction>>();

        private JunctionPlaces _places;

        public JunctionCache(RoadIndex index)
        {
            _index = index;
        }

        public JunctionPlaces Places => _places ??= new JunctionPlaces(_index);

        public IReadOnlyList<Junction> On(int roadId)
        {
            if (!_junctions.TryGetValue(roadId, out IReadOnlyList<Junction> junctions))
            {
                junctions = JunctionFinder.Find(_index, new[] { roadId });
                _junctions[roadId] = junctions;
            }

            return junctions;
        }

        /// <param name="links">中に入った道路。始点側の場所で表す。</param>
        public SolvedJunction Solve(IReadOnlyCollection<JunctionPlace> places, IReadOnlyCollection<JunctionPass> links)
        {
            // 場所は Refresh のたびに作り直すので、番号と隣の様子で見分ける。
            string key = string.Join(";", places.OrderBy(place => place.Ids[0]).Select(KeyOf));
            if (!_solved.TryGetValue(key, out SolvedJunction solved))
            {
                solved = new SolvedJunction(places, links, FindRoad);
                _solved[key] = solved;
            }

            return solved;

            string KeyOf(JunctionPlace place) => string.Join(",", place.Ids) + ":" + string.Join(
                ",", place.Passes.OrderBy(pass => pass.RoadId).ThenBy(pass => pass.Distance).Select(pass =>
                    $"{pass.RoadId}{Mark(pass.Previous, links.Contains(pass.Previous))}{Mark(pass.Next, links.Contains(pass))}"));

            static string Mark(JunctionPass next, bool isInside) => next == null ? "-" : isInside ? "+" : "=";
        }

        /// <summary>場所の並びはいつも調べ直す。ほかの道路を足しただけでも、変わることがあるため。</summary>
        public void Refresh(ICollection<int> changedRoadIds)
        {
            _places = null;
            _junctions.Clear();
            foreach (int id in changedRoadIds)
            {
                _roads.Remove(id);
            }

            foreach (string key in _solved.Where(item => item.Value.RoadIds.Any(changedRoadIds.Contains))
                .Select(item => item.Key).ToArray())
            {
                _solved.Remove(key);
            }
        }

        /// <returns>形を作れない道路なら null。</returns>
        private JunctionRoad FindRoad(int roadId)
        {
            if (!_roads.TryGetValue(roadId, out JunctionRoad road))
            {
                road = _index.Shape(roadId) == null ? null : new JunctionRoad(_index, roadId);
                _roads[roadId] = road;
            }

            return road;
        }
    }
}
