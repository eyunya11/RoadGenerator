using System;
using System.Collections.Generic;
using System.Linq;

namespace RoadGenerator.Core
{
    /// <summary>2つの道路網を比べて、作り直しが要る道路を見つける。</summary>
    public static class RoadNetworkDiff
    {
        /// <returns>足した道路、消えた道路、中身、端の位置、交わり、設備が変わった道路の番号。小さい順。</returns>
        public static IReadOnlyList<int> ChangedRoadIds(RoadNetwork before, RoadNetwork after)
        {
            Dictionary<int, Road> oldRoads = FirstRoads(before);
            Dictionary<int, Road> newRoads = FirstRoads(after);
            Dictionary<int, RoadNode> oldNodes = FirstNodes(before);
            Dictionary<int, RoadNode> newNodes = FirstNodes(after);
            HashSet<int> crossed = ChangedByCrossings(before, after);
            crossed.UnionWith(ChangedByEquipment(before, after));
            crossed.IntersectWith(oldRoads.Keys.Union(newRoads.Keys));
            return oldRoads.Keys.Union(newRoads.Keys)
                .Where(id => crossed.Contains(id) || !oldRoads.TryGetValue(id, out Road a) || !newRoads.TryGetValue(id, out Road b)
                    || !HasSameValues(a, b)
                    || !HasSamePlace(oldNodes, newNodes, a.StartNodeId)
                    || !HasSamePlace(oldNodes, newNodes, a.EndNodeId))
                .OrderBy(id => id)
                .ToArray();
        }

        /// <summary>
        /// 交差点の設備の、手で変えた所が同じか。信号の秒数だけが違うときは、<see cref="ChangedRoadIds"/> には出ない。
        /// </summary>
        public static bool HasSameJunctionEdits(RoadNetwork before, RoadNetwork after) =>
            !Changes(before.JunctionEdits, after.JunctionEdits, HasSameValues).Any();

        /// <returns>
        /// 足した交わり、消えた交わり、変わった交わりの、道路の番号。種類が変わると、主の道路が入れ替わることがあるので、
        /// その道路の交わりも、変わったとみなす。
        /// </returns>
        internal static HashSet<int> ChangedByCrossings(RoadNetwork before, RoadNetwork after)
        {
            Dictionary<int, RoadCrossing> old = FirstCrossings(before);
            Dictionary<int, RoadCrossing> current = FirstCrossings(after);
            Dictionary<int, Road> oldRoads = FirstRoads(before);
            Dictionary<int, Road> newRoads = FirstRoads(after);
            var changed = new HashSet<int>();
            foreach (int id in old.Keys.Union(current.Keys))
            {
                old.TryGetValue(id, out RoadCrossing a);
                current.TryGetValue(id, out RoadCrossing b);
                if (a == null || b == null || !HasSameValues(a, b)
                    || HasNewType(a.FirstRoadId) || HasNewType(a.SecondRoadId))
                {
                    foreach (RoadCrossing crossing in new[] { a, b }.Where(crossing => crossing != null))
                    {
                        changed.Add(crossing.FirstRoadId);
                        changed.Add(crossing.SecondRoadId);
                    }
                }
            }

            return changed;

            bool HasNewType(int roadId) =>
                oldRoads.TryGetValue(roadId, out Road old) && newRoads.TryGetValue(roadId, out Road current)
                && old.TypeId != current.TypeId;
        }

        /// <returns>途中の横断歩道か、手で変えた設備が変わった道路。信号の秒数は、形に関わらないので除く。</returns>
        internal static HashSet<int> ChangedByEquipment(RoadNetwork before, RoadNetwork after)
        {
            var changed = new HashSet<int>();
            changed.UnionWith(Changes(before.Crosswalks, after.Crosswalks, HasSameValues)
                .Select(crosswalk => crosswalk.RoadId));
            foreach (int placeId in Changes(ShapesOf(before), ShapesOf(after), HasSameValues)
                .SelectMany(edit => edit.PlaceIds))
            {
                changed.UnionWith(before.RoadsAt(placeId));
                changed.UnionWith(after.RoadsAt(placeId));
            }

            return changed;
        }

        /// <summary>手で変えた設備のうち、道路や交差点の形に関わる所。</summary>
        private static List<JunctionEdit> ShapesOf(RoadNetwork network) => network.JunctionEdits.Select(edit =>
        {
            JunctionEdit shape = edit.Clone();
            shape.Signal = new SignalEdit { Style = edit.Signal.Style, Age = edit.Signal.Age };
            return shape;
        }).Where(edit => !edit.IsEmpty || edit.Mouths.Count > 0).ToList();

        /// <summary>どちらか片方にだけあるもの。</summary>
        private static IEnumerable<T> Changes<T>(List<T> a, List<T> b, Func<T, T, bool> isSame) =>
            a.Where(item => !b.Any(other => isSame(item, other)))
                .Concat(b.Where(item => !a.Any(other => isSame(item, other))));

        // 同じ番号が2つ以上あれば、表示と同じように、先のものだけを使う。
        private static Dictionary<int, Road> FirstRoads(RoadNetwork network) =>
            network.Roads.GroupBy(road => road.Id).ToDictionary(same => same.Key, same => same.First());

        private static Dictionary<int, RoadNode> FirstNodes(RoadNetwork network) =>
            network.Nodes.GroupBy(node => node.Id).ToDictionary(same => same.Key, same => same.First());

        private static Dictionary<int, RoadCrossing> FirstCrossings(RoadNetwork network) =>
            network.Crossings.GroupBy(crossing => crossing.Id).ToDictionary(same => same.Key, same => same.First());

        private static bool HasSamePlace(
            Dictionary<int, RoadNode> before, Dictionary<int, RoadNode> after, int nodeId)
        {
            before.TryGetValue(nodeId, out RoadNode a);
            after.TryGetValue(nodeId, out RoadNode b);
            return a == null || b == null ? a == b : a.Position.Equals(b.Position);
        }

        private static bool HasSameValues(Road a, Road b) =>
            a.StartNodeId == b.StartNodeId && a.EndNodeId == b.EndNodeId
            && a.TypeId == b.TypeId && a.HasCollider == b.HasCollider
            && HasSameItems(a.Corners, b.Corners, HasSameValues)
            && HasSameItems(a.Heights, b.Heights, HasSameValues)
            && HasSameItems(a.Ranges, b.Ranges, HasSameValues);

        private static bool HasSameValues(RoadCrossing a, RoadCrossing b) =>
            a.FirstRoadId == b.FirstRoadId && a.FirstDistance.Equals(b.FirstDistance)
            && a.SecondRoadId == b.SecondRoadId && a.SecondDistance.Equals(b.SecondDistance)
            && a.Position.Equals(b.Position) && a.Kind == b.Kind && a.IsIgnored == b.IsIgnored;

        private static bool HasSameValues(RoadCrosswalk a, RoadCrosswalk b) =>
            a.Id == b.Id && a.RoadId == b.RoadId && a.Distance.Equals(b.Distance) && a.HasButton == b.HasButton;

        private static bool HasSameValues(JunctionEdit a, JunctionEdit b) =>
            a.PlaceIds.SequenceEqual(b.PlaceIds) && a.Control == b.Control && a.Signal.IsSame(b.Signal)
            && HasSameItems(a.Mouths, b.Mouths, HasSameValues);

        private static bool HasSameValues(MouthEdit a, MouthEdit b) =>
            a.IsSameMouth(b) && a.Crosswalk == b.Crosswalk && a.StopLine == b.StopLine && a.StopSign == b.StopSign;

        private static bool HasSameItems<T>(List<T> a, List<T> b, Func<T, T, bool> isSame) =>
            a.Count == b.Count && a.Zip(b, isSame).All(same => same);

        private static bool HasSameValues(RoadCorner a, RoadCorner b) =>
            a.Position.Equals(b.Position) && a.Mode == b.Mode && a.Radius.Equals(b.Radius)
            && a.ModeBeforeFree == b.ModeBeforeFree
            && a.StartLength.Equals(b.StartLength) && a.StartHandle.Equals(b.StartHandle)
            && a.EndHandle.Equals(b.EndHandle) && a.EndLength.Equals(b.EndLength);

        private static bool HasSameValues(RoadHeight a, RoadHeight b) =>
            a.Distance.Equals(b.Distance) && a.Height.Equals(b.Height);

        private static bool HasSameValues(RoadRange a, RoadRange b) =>
            a.Start.Equals(b.Start) && a.End.Equals(b.End) && a.Side == b.Side && a.Kind == b.Kind
            && a.Style == b.Style && a.Color == b.Color && a.Form == b.Form
            && a.Object == b.Object && a.IsOn == b.IsOn;
    }
}
