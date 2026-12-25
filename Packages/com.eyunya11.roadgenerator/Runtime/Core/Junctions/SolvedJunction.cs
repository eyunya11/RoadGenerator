using System;
using System.Collections.Generic;
using System.Linq;

namespace RoadGenerator.Core
{
    /// <summary>まとまった場所を1つの交差点として計算した結果。</summary>
    internal sealed class SolvedJunction
    {
        private readonly JunctionOutline _outline;

        /// <param name="links">中に入った道路。始点側の場所で表す。</param>
        /// <param name="edits">手で変えた設備。</param>
        public SolvedJunction(
            IReadOnlyCollection<JunctionPlace> places, IReadOnlyCollection<JunctionPass> links,
            Func<int, JunctionRoad> findRoad, IReadOnlyList<JunctionEdit> edits)
        {
            List<JunctionArm> arms = ArmsOf(places, links, findRoad);
            RoadIds = places.SelectMany(place => place.Passes).Select(pass => pass.RoadId).Distinct()
                .OrderBy(id => id).ToArray();
            _outline = JunctionOutline.Find(arms, edits);
            if (_outline != null)
            {
                Junction = Create(places, links, findRoad);
            }
        }

        /// <summary>外周がつながらず、交差点にできないときは null。</summary>
        public Junction Junction { get; }

        public IReadOnlyList<int> RoadIds { get; }

        public IReadOnlyList<JunctionArm> Mouths => _outline?.Mouths ?? Array.Empty<JunctionArm>();

        public double MouthDistance(JunctionArm mouth) => _outline.MouthDistance(mouth);

        public MouthLayout LayoutOf(JunctionArm mouth) => _outline.Equipment.LayoutOf(mouth);

        private static List<JunctionArm> ArmsOf(
            IEnumerable<JunctionPlace> places, IReadOnlyCollection<JunctionPass> links,
            Func<int, JunctionRoad> findRoad)
        {
            const double AtEnd = 0.01;
            var arms = new List<JunctionArm>();
            foreach (JunctionPass pass in places.SelectMany(place => place.Passes))
            {
                JunctionRoad road = findRoad(pass.RoadId);
                if (road == null)
                {
                    continue;
                }

                double distance = Math.Min(pass.Distance, road.Shape.Length);
                if (distance > AtEnd)
                {
                    arms.Add(new JunctionArm(road, pass, -1, links.Contains(pass.Previous)));
                }

                if (distance < road.Shape.Length - AtEnd)
                {
                    arms.Add(new JunctionArm(road, pass, 1, links.Contains(pass)));
                }
            }

            return arms;
        }

        private Junction Create(
            IReadOnlyCollection<JunctionPlace> places, IReadOnlyCollection<JunctionPass> links,
            Func<int, JunctionRoad> findRoad)
        {
            (JunctionArm First, JunctionArm Second)? main = _outline.Main;
            JunctionMouth[] mouths = Mouths.Select(arm => new JunctionMouth(
                arm.Road.Id, arm.Pass.Place.IdsOn(arm.Road.Id), arm.Sign > 0, MouthDistance(arm),
                arm == main?.First || arm == main?.Second, _outline.Equipment.LayoutOf(arm),
                _outline.Equipment.AutomaticOf(arm), _outline.Equipment.WantedOf(arm),
                _outline.Equipment.EditOf(arm))).ToArray();
            JunctionPlace first = places.OrderBy(place => place.Ids[0]).First();
            return new Junction(
                _outline, places.SelectMany(place => place.Ids).OrderBy(id => id).ToArray(), RoadIds, mouths,
                _outline.Sides.Select(CornerOf).ToArray(), GapsOf(places, links, findRoad), first.Position,
                _outline.Equipment.Control, _outline.Equipment.AutomaticControl,
                _outline.Equipment.ChosenControl);
        }

        private static JunctionCorner CornerOf(JunctionSide side)
        {
            int index = Math.Max(0, side.Bends.FindIndex(bend => bend.IsCorner));
            JunctionBend corner = side.Bends.Find(bend => bend.IsCorner);
            Vec2 position = side.Bends.Count == 0
                ? side.Pieces[0].At((side.Pieces[0].Start + side.Pieces[0].End) / 2)
                : (side.Pieces[index].At(side.Pieces[index].End)
                    + side.Pieces[index + 1].At(side.Pieces[index + 1].Start)) * 0.5;
            return new JunctionCorner(
                corner?.Cut ?? 0, side.Bends.Any(bend => bend.IsShortened), corner == null, position);
        }

        /// <summary>場所ごとに口から口までを切る。中に入った道路では、続く区間を1つにする。</summary>
        private IReadOnlyList<(int RoadId, RoadGap Gap)> GapsOf(
            IEnumerable<JunctionPlace> places, IReadOnlyCollection<JunctionPass> links,
            Func<int, JunctionRoad> findRoad)
        {
            var gaps = new List<(int RoadId, RoadGap Gap)>();
            JunctionPass[] passes = places.SelectMany(place => place.Passes)
                .Where(pass => findRoad(pass.RoadId) != null && !links.Contains(pass.Previous))
                .OrderBy(pass => pass.RoadId).ThenBy(pass => pass.Distance).ToArray();
            foreach (JunctionPass pass in passes)
            {
                JunctionPass last = pass;
                while (links.Contains(last))
                {
                    last = last.Next;
                }

                gaps.Add((pass.RoadId, new RoadGap(
                    EndOf(pass, -1) ?? 0, EndOf(last, 1) ?? findRoad(pass.RoadId).Shape.Length)));
            }

            return gaps;

            double? EndOf(JunctionPass pass, int sign)
            {
                JunctionArm mouth = Mouths.FirstOrDefault(arm => arm.Pass == pass && arm.Sign == sign);
                return mouth == null ? (double?)null : MouthDistance(mouth);
            }
        }
    }
}
