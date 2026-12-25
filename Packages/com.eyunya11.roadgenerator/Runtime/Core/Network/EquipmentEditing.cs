using System;
using System.Collections.Generic;
using System.Linq;

namespace RoadGenerator.Core
{
    /// <summary>交差点の設備と、道路の途中の横断歩道を変える操作。</summary>
    internal sealed class EquipmentEditing
    {
        /// <summary>横断歩道の停止線から、道路の端、交差点、ほかの横断歩道まで空ける長さ（m）。</summary>
        private const double FreeLength = 2;

        private readonly RoadNetwork _network;
        private readonly IRoadTypeSource _types;
        private readonly Func<int> _takeId;
        private readonly Func<int, IEnumerable<int>, EditResult> _done;

        /// <param name="takeId">新しい番号を決める。</param>
        /// <param name="done">変わった道路を伝えて、編集を終える。</param>
        public EquipmentEditing(
            RoadNetwork network, IRoadTypeSource types, Func<int> takeId, Func<int, IEnumerable<int>, EditResult> done)
        {
            _network = network;
            _types = types;
            _takeId = takeId;
            _done = done;
        }

        public EditResult SetControl(int placeId, JunctionControl control)
        {
            if (!_network.HasPlace(placeId))
            {
                return EditResult.Failed(EditError.NotFound);
            }

            FindOrAdd(placeId).Control = control;
            return Finish(new[] { placeId });
        }

        public EditResult SetMouths(IReadOnlyList<(int PlaceId, MouthEdit Edit)> mouths)
        {
            if (!mouths.All(mouth => _network.RoadsAt(mouth.PlaceId).Contains(mouth.Edit.RoadId)))
            {
                return EditResult.Failed(EditError.NotFound);
            }

            foreach ((int placeId, MouthEdit edit) in mouths)
            {
                JunctionEdit saved = FindOrAdd(placeId);
                saved.Mouths.RemoveAll(edit.IsSameMouth);
                saved.Mouths.Add(edit.Clone());
            }

            return Finish(mouths.Select(mouth => mouth.PlaceId));
        }

        public EditResult Clear(IEnumerable<int> placeIds)
        {
            int[] ids = placeIds.ToArray();
            _network.JunctionEdits.RemoveAll(edit => edit.PlaceIds.Any(ids.Contains));
            return Finish(ids);
        }

        public EditResult AddCrosswalk(int roadId, double distance)
        {
            EditError error = Check(roadId, distance, 0);
            if (error != EditError.None)
            {
                return EditResult.Failed(error);
            }

            _network.Crosswalks.Add(new RoadCrosswalk { Id = _takeId(), RoadId = roadId, Distance = distance });
            return _done(roadId, new[] { roadId });
        }

        public EditResult MoveCrosswalk(int crosswalkId, double distance)
        {
            RoadCrosswalk crosswalk = _network.FindCrosswalk(crosswalkId);
            EditError error = crosswalk == null
                ? EditError.NotFound
                : Check(crosswalk.RoadId, distance, crosswalkId);
            if (error != EditError.None)
            {
                return EditResult.Failed(error);
            }

            crosswalk.Distance = distance;
            return _done(crosswalk.RoadId, new[] { crosswalk.RoadId });
        }

        public EditResult RemoveCrosswalk(int crosswalkId)
        {
            RoadCrosswalk crosswalk = _network.FindCrosswalk(crosswalkId);
            if (crosswalk == null)
            {
                return EditResult.Failed(EditError.NotFound);
            }

            _network.Crosswalks.Remove(crosswalk);
            return _done(crosswalk.RoadId, new[] { crosswalk.RoadId });
        }

        private JunctionEdit FindOrAdd(int placeId)
        {
            JunctionEdit edit = _network.FindJunctionEdit(placeId);
            if (edit == null)
            {
                edit = new JunctionEdit { PlaceIds = { placeId } };
                _network.JunctionEdits.Add(edit);
            }

            return edit;
        }

        private EditResult Finish(IEnumerable<int> placeIds)
        {
            foreach (JunctionEdit edit in _network.JunctionEdits)
            {
                edit.Mouths.RemoveAll(mouth => mouth.IsEmpty);
            }

            _network.JunctionEdits.RemoveAll(edit => edit.IsEmpty);
            return _done(0, placeIds.SelectMany(_network.RoadsAt).Where(id => _network.FindRoad(id) != null));
        }

        /// <param name="exceptId">動かしている横断歩道。</param>
        private EditError Check(int roadId, double distance, int exceptId)
        {
            var index = new RoadIndex(_network, _types);
            RoadShape shape = _network.FindRoad(roadId) == null ? null : index.Shape(roadId);
            if (shape == null)
            {
                return EditError.NotFound;
            }

            if (!Vec3.IsNumber(distance))
            {
                return EditError.NotFinite;
            }

            if (distance < 0 || distance > shape.Length)
            {
                return EditError.NoRoom;
            }

            JunctionRoad road = index.JunctionCache.FindRoad(roadId);
            double reach = ReachAt(distance) + FreeLength;
            bool isFree = distance >= reach && distance <= shape.Length - reach
                && index.GapsOf(roadId).All(gap => distance <= gap.Start - reach || distance >= gap.End + reach)
                && _network.Crosswalks.Where(other => other.RoadId == roadId && other.Id != exceptId)
                    .All(other => Math.Abs(other.Distance - distance) >= reach + ReachAt(other.Distance));
            return isFree ? EditError.None : EditError.NoRoom;

            // 真ん中から、停止線の外側の端まで。
            double ReachAt(double center) =>
                MarkSizes.CrosswalkWidthOn(road.LayoutAt(center)) / 2 + MarkSizes.StopLineGap + MarkSizes.StopLine;
        }
    }
}
