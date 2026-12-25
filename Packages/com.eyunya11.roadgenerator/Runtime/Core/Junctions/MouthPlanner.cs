using System;
using System.Collections.Generic;
using System.Linq;

namespace RoadGenerator.Core
{
    /// <summary>交差点の種類と、口ごとの設備の場所を決める。</summary>
    internal sealed class MouthPlanner
    {
        /// <summary>横断歩道を斜めにする限度。</summary>
        private static readonly double SteepestSlant = Math.Tan(30 * Math.PI / 180);

        private readonly JunctionOutline _outline;
        private readonly Dictionary<JunctionArm, MouthLayout> _layouts = new Dictionary<JunctionArm, MouthLayout>();

        /// <param name="corners">角の曲がりが終わる所の、場所からの長さ。</param>
        /// <param name="edits">手で変えた設備。</param>
        public MouthPlanner(
            JunctionOutline outline, IReadOnlyDictionary<JunctionArm, double> corners,
            IReadOnlyList<JunctionEdit> edits)
        {
            _outline = outline;
            IReadOnlyList<JunctionArm> mouths = outline.Mouths;
            var sections = new List<MouthSection>();
            foreach (JunctionArm mouth in mouths)
            {
                double distance = mouth.Distance + mouth.Sign * Math.Min(corners[mouth], mouth.Room);
                sections.Add(new MouthSection(mouth.Road, distance, mouth.Sign));
            }

            MouthTraits[] traits = mouths.Select((mouth, i) => sections[i].CreateTraits(
                mouth == outline.Main?.First || mouth == outline.Main?.Second)).ToArray();
            int[] placeIds = outline.Places.SelectMany(place => place.Ids).OrderBy(id => id).ToArray();
            JunctionControl chosen = placeIds
                .Select(id => edits.FirstOrDefault(edit => edit.PlaceIds.Contains(id))?.Control ?? JunctionControl.Auto)
                .FirstOrDefault(control => control != JunctionControl.Auto);
            Control = chosen == JunctionControl.Auto ? EquipmentRules.ControlFor(traits) : chosen;

            IReadOnlyList<MouthEquipment> equipment = EquipmentRules.Decide(
                traits, Control, mouths.Select(mouth => FindEdit(mouth, edits)).ToArray());
            for (int i = 0; i < mouths.Count; i++)
            {
                _layouts[mouths[i]] = Place(mouths[i], sections[i], equipment[i]);
            }
        }

        public JunctionControl Control { get; }

        public MouthLayout LayoutOf(JunctionArm mouth) => _layouts[mouth];

        /// <summary>設備が入る口の、場所からの長さ。設備がなければ0。</summary>
        public double ReachOf(JunctionArm mouth)
        {
            MouthLayout layout = LayoutOf(mouth);
            return layout.Equipment.HasStopLine ? mouth.Outward(layout.StopLineEnd) + MarkSizes.MouthMargin
                : layout.Equipment.HasCrosswalk
                    ? FarSide(mouth, layout) + layout.CrosswalkWidth + MarkSizes.MouthMargin
                    : 0;
        }

        private static MouthEdit FindEdit(JunctionArm mouth, IEnumerable<JunctionEdit> edits) =>
            edits.Where(edit => edit.PlaceIds.Any(mouth.Pass.Place.Ids.Contains)).SelectMany(edit => edit.Mouths)
                .FirstOrDefault(edit => edit.RoadId == mouth.Road.Id && edit.LeavesForward == mouth.Sign > 0);

        /// <summary>道路に入るまで、横断歩道、停止線の順に外す。</summary>
        private MouthLayout Place(JunctionArm mouth, MouthSection section, MouthEquipment equipment)
        {
            (double middle, double slant) = FindReference(mouth);
            MouthLayout layout = Create(equipment, false);
            _layouts[mouth] = layout;
            if (!Fits() && equipment.HasCrosswalk)
            {
                equipment = new MouthEquipment(false, equipment.HasStopLine, equipment.HasStopSign);
                _layouts[mouth] = layout = Create(equipment, true);
            }

            if (!Fits() && equipment.HasStopLine)
            {
                equipment = new MouthEquipment(false, false, equipment.HasStopSign);
                layout = Create(equipment, true);
            }

            if (mouth.IsRoadEnd)
            {
                layout.FitText(mouth.Distance + mouth.Sign * mouth.Room);
            }

            return layout;

            bool Fits() => !mouth.IsRoadEnd || ReachOf(mouth) <= mouth.Room;

            MouthLayout Create(MouthEquipment items, bool isReduced)
            {
                // 縁の延長が斜めすぎる所では、傾きを抑え、いちばん出ている所に合わせて外へ離す。
                double half = mouth.Road.Half;
                double lean = Math.Max(-SteepestSlant, Math.Min(SteepestSlant, slant));
                double start = middle + Math.Abs(slant - lean) * half + MarkSizes.CrosswalkGap;
                double width = items.HasCrosswalk ? section.CrosswalkWidth : 0;
                double front = items.HasCrosswalk
                    ? start + Math.Abs(lean) * half + width
                    : middle + Math.Abs(slant) * half;
                return new MouthLayout(
                    items, isReduced, mouth.Sign, width, mouth.Distance + mouth.Sign * start, mouth.Sign * lean,
                    mouth.Distance + mouth.Sign * (front + MarkSizes.StopLineGap), section.EntryLanes);
            }
        }

        /// <summary>横断歩道の交差点側の端のうち、いちばん外の長さ。</summary>
        private static double FarSide(JunctionArm mouth, MouthLayout layout) => Math.Max(
            mouth.Outward(layout.CrosswalkStartAt(mouth.Road.Half)),
            mouth.Outward(layout.CrosswalkStartAt(-mouth.Road.Half)));

        /// <summary>交わる道路の車道の縁を延ばした線を、この道路から見て求める。</summary>
        /// <returns>中心線での、場所からの長さと、左へ1 m移るごとに増える長さ。</returns>
        private (double Middle, double Slant) FindReference(JunctionArm mouth)
        {
            double half = mouth.Road.Half;
            JunctionSide leaving = _outline.Sides.Single(side => side.Start == mouth);
            JunctionSide arriving = _outline.Sides.Single(side => side.End == mouth);
            bool hasFirst = leaving.Bends.Count > 0 && leaving.Bends[0].IsCorner;
            bool hasLast = arriving.Bends.Count > 0 && arriving.Bends[arriving.Bends.Count - 1].IsCorner;

            // 出ていく縁は、終点へ向かう口では右、始点へ向かう口では左にある。
            double first = hasFirst ? mouth.Outward(leaving.Pieces[0].End) : 0;
            double last = hasLast ? mouth.Outward(arriving.Pieces[arriving.Pieces.Count - 1].Start) : 0;
            if (hasFirst && hasLast)
            {
                return ((first + last) / 2, (last - first) * mouth.Sign / (2 * half));
            }

            if (!hasFirst && !hasLast)
            {
                return (0, 0);
            }

            JunctionEdgePiece own = hasFirst ? leaving.Pieces[0] : arriving.Pieces[arriving.Pieces.Count - 1];
            JunctionEdgePiece other = hasFirst ? leaving.Pieces[1] : arriving.Pieces[arriving.Pieces.Count - 2];
            Vec2 along = mouth.Road.Shape.Plan.PointAt(hasFirst ? own.End : own.Start).Direction;
            Vec2 edge = other.DirectionAt(hasFirst ? other.Start : other.End);
            double slant = Vec2.Dot(edge, along) * mouth.Sign / Vec2.Dot(edge, along.Left());
            double at = hasFirst ? first : last;
            return (at - slant * own.Side * half, slant);
        }
    }
}
