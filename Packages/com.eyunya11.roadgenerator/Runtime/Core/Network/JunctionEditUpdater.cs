using System;
using System.Collections.Generic;
using System.Linq;

namespace RoadGenerator.Core
{
    /// <summary>道路の番号や向き、場所の番号が変わったときに、手で変えた設備を付け替える。</summary>
    internal sealed class JunctionEditUpdater
    {
        private const double AtPlace = 0.01;

        private readonly RoadNetwork _network;
        private Dictionary<int, Vec2> _places;

        public JunctionEditUpdater(RoadNetwork network)
        {
            _network = network;
            _places = FindPlaces();
        }

        /// <summary>道路の向きを変えたことを伝える。</summary>
        public void Reversed(int roadId) => Change(roadId, (_, isForward) => new[] { (roadId, !isForward) });

        /// <summary>2本を1本にまとめたことを伝える。</summary>
        /// <param name="isReversed">消えた道路の向きが、残った道路と逆か。</param>
        public void Merged(int removedId, int keptId, bool isReversed) =>
            Change(removedId, (_, isForward) => new[] { (keptId, isForward != isReversed) });

        /// <summary>道路を2本に分けることを伝える。分ける前に呼ぶ。</summary>
        /// <param name="secondId">終点側の道路。</param>
        public void Splitting(Road road, double distance, int secondId) => Change(road.Id, (edit, isForward) =>
        {
            // 自分自身と交わる道路では、分けたあとの両方に、同じ変更を付ける。
            double[] distances = edit.PlaceIds.SelectMany(id => DistancesOf(road, id)).ToArray();
            bool isSecond = distances.Any(at => IsAfter(at));
            bool isFirst = distances.Length == 0 || distances.Any(at => !IsAfter(at));
            return new[] { (road.Id, isFirst), (secondId, isSecond) }.Where(item => item.Item2)
                .Select(item => (item.Item1, isForward));

            bool IsAfter(double at) => Math.Abs(at - distance) <= AtPlace ? isForward : at > distance;
        });

        /// <summary>点を、ほかの点と1つにしたことを伝える。</summary>
        public void Replaced(int oldNodeId, int newNodeId)
        {
            foreach (JunctionEdit edit in _network.JunctionEdits.Where(edit => edit.PlaceIds.Contains(oldNodeId)).ToArray())
            {
                MovePlace(edit, oldNodeId, newNodeId);
            }
        }

        /// <summary>交わりを直したあとに呼ぶ。なくなった場所の変更を、同じ所にできた場所へ移す。</summary>
        public void Update()
        {
            Dictionary<int, Vec2> now = FindPlaces();
            foreach (JunctionEdit edit in _network.JunctionEdits.ToArray())
            {
                foreach (int id in edit.PlaceIds.Where(id => !now.ContainsKey(id) && _places.ContainsKey(id)).ToArray())
                {
                    // 前からある場所は、別の交差点なので選ばない。
                    int near = now.Where(place => !_places.ContainsKey(place.Key))
                        .Select(place => (place.Key, Length: (place.Value - _places[id]).Length))
                        .Where(place => place.Length <= JunctionPlaces.SamePlace)
                        .OrderBy(place => place.Length).ThenBy(place => place.Key)
                        .Select(place => place.Key).FirstOrDefault();
                    MovePlace(edit, id, near);
                }
            }

            foreach (JunctionEdit edit in _network.JunctionEdits.Where(edit => edit.PlaceIds.All(now.ContainsKey)))
            {
                var roads = new HashSet<int>(edit.PlaceIds.SelectMany(_network.RoadsAt));
                edit.Mouths.RemoveAll(mouth => !roads.Contains(mouth.RoadId));
            }

            _network.JunctionEdits.RemoveAll(edit => edit.PlaceIds.Count == 0 || edit.IsEmpty);
            _places = now;
        }

        /// <param name="to">新しい場所。なければ0。</param>
        private void MovePlace(JunctionEdit edit, int from, int to)
        {
            JunctionEdit other = to == 0 ? null : _network.FindJunctionEdit(to);
            edit.PlaceIds.Remove(from);
            if (other != null && other != edit)
            {
                other.Control = other.Control == JunctionControl.Auto ? edit.Control : other.Control;
                other.Signal = other.Signal.IsEmpty ? edit.Signal.Clone() : other.Signal;
                other.Mouths.AddRange(edit.Mouths.Where(mouth => !other.Mouths.Any(mouth.IsSameMouth))
                    .Select(mouth => mouth.Clone()).ToArray());
            }
            else if (to != 0 && other == null)
            {
                edit.PlaceIds.Add(to);
                edit.PlaceIds.Sort();
            }
        }

        /// <param name="change">変更と、終点へ向かう口かどうかから、付け替える先を決める。</param>
        private void Change(int roadId, Func<JunctionEdit, bool, IEnumerable<(int RoadId, bool LeavesForward)>> change)
        {
            foreach (JunctionEdit edit in _network.JunctionEdits)
            {
                var mouths = new List<MouthEdit>();
                foreach (MouthEdit mouth in edit.Mouths)
                {
                    IEnumerable<(int RoadId, bool LeavesForward)> targets = mouth.RoadId == roadId
                        ? change(edit, mouth.LeavesForward)
                        : new[] { (mouth.RoadId, mouth.LeavesForward) };
                    foreach ((int id, bool isForward) in targets)
                    {
                        MouthEdit moved = mouth.Clone();
                        moved.RoadId = id;
                        moved.LeavesForward = isForward;
                        if (!mouths.Any(moved.IsSameMouth))
                        {
                            mouths.Add(moved);
                        }
                    }
                }

                edit.Mouths = mouths;
            }
        }

        /// <summary>場所の、道路に沿った距離。自分自身と交わる所や、輪になった道路では2つある。</summary>
        private IEnumerable<double> DistancesOf(Road road, int placeId)
        {
            RoadCrossing crossing = _network.FindCrossing(placeId);
            if (crossing?.FirstRoadId == road.Id)
            {
                yield return crossing.FirstDistance;
            }

            if (crossing?.SecondRoadId == road.Id)
            {
                yield return crossing.SecondDistance;
            }

            if (road.StartNodeId == placeId)
            {
                yield return 0;
            }

            if (road.EndNodeId == placeId)
            {
                yield return double.PositiveInfinity;
            }

            RoadNode node = _network.FindNode(placeId);
            if (node?.OnRoadId == road.Id)
            {
                yield return node.OnRoadDistance;
            }
        }

        private Dictionary<int, Vec2> FindPlaces()
        {
            var places = new Dictionary<int, Vec2>();
            foreach (RoadNode node in _network.Nodes)
            {
                places[node.Id] = node.Position.Plan;
            }

            foreach (RoadCrossing crossing in _network.Crossings)
            {
                places[crossing.Id] = crossing.Position.Plan;
            }

            return places;
        }
    }
}
