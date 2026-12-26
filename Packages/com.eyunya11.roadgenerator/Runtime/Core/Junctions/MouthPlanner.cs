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

        /// <summary>隣の口の横断歩道と、縁石の近くで重なってもよい長さ（m）。縞は1本ずつ離れているので、ぶつからない。</summary>
        private const double AllowedOverlap = 0.5;

        /// <summary>縁が平行とみなす、角度の正弦。</summary>
        private const double Parallel = 1e-6;

        private readonly JunctionOutline _outline;
        private readonly Dictionary<JunctionArm, MouthLayout> _layouts = new Dictionary<JunctionArm, MouthLayout>();
        private readonly MouthEdit[] _edits;
        private readonly IReadOnlyList<MouthEquipment> _automatic;
        private readonly IReadOnlyList<MouthEquipment> _wanted;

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
            ChosenControl = placeIds
                .Select(id => edits.FirstOrDefault(edit => edit.PlaceIds.Contains(id))?.Control ?? JunctionControl.Auto)
                .FirstOrDefault(control => control != JunctionControl.Auto);
            Signal = placeIds.Select(id => edits.FirstOrDefault(edit => edit.PlaceIds.Contains(id))?.Signal)
                .FirstOrDefault(signal => signal?.IsEmpty == false) ?? new SignalEdit();
            AutomaticControl = EquipmentRules.ControlFor(traits);
            Control = ChosenControl == JunctionControl.Auto ? AutomaticControl : ChosenControl;

            _edits = mouths.Select(mouth => FindEdit(mouth, edits)).ToArray();
            _automatic = EquipmentRules.Decide(traits, Control, new MouthEdit[mouths.Count]);
            _wanted = EquipmentRules.Decide(traits, Control, _edits);
            for (int i = 0; i < mouths.Count; i++)
            {
                _layouts[mouths[i]] = Place(mouths[i], sections[i], _wanted[i]);
            }
        }

        public JunctionControl Control { get; }

        /// <summary>手で変えなければ決まる、交差点の種類。</summary>
        public JunctionControl AutomaticControl { get; }

        /// <summary>手で選んだ、交差点の種類。</summary>
        public JunctionControl ChosenControl { get; }

        /// <summary>手で変えた、信号の形と秒数。変えていなければ空。</summary>
        public SignalEdit Signal { get; }

        public MouthLayout LayoutOf(JunctionArm mouth) => _layouts[mouth];

        /// <summary>手で変えなければ付く設備。</summary>
        public MouthEquipment AutomaticOf(JunctionArm mouth) => _automatic[IndexOf(mouth)];

        /// <summary>道路に入れば付く設備。</summary>
        public MouthEquipment WantedOf(JunctionArm mouth) => _wanted[IndexOf(mouth)];

        /// <returns>手で変えていなければ null。</returns>
        public MouthEdit EditOf(JunctionArm mouth) => _edits[IndexOf(mouth)];

        /// <summary>設備が入る口の、場所からの長さ。設備がなければ0。</summary>
        public double ReachOf(JunctionArm mouth)
        {
            MouthLayout layout = LayoutOf(mouth);
            return layout.Equipment.HasStopLine ? mouth.Outward(layout.StopLineEnd) + MarkSizes.MouthMargin
                : layout.Equipment.HasCrosswalk
                    ? FarSide(mouth, layout) + layout.CrosswalkWidth + MarkSizes.MouthMargin
                    : 0;
        }

        private int IndexOf(JunctionArm mouth) =>
            Enumerable.Range(0, _outline.Mouths.Count).First(i => _outline.Mouths[i] == mouth);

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
                if (items.HasCrosswalk)
                {
                    start = Math.Max(start, FindClearStart(mouth, lean));
                }

                double width = items.HasCrosswalk ? section.CrosswalkWidth : 0;
                double front = items.HasCrosswalk
                    ? start + Math.Abs(lean) * half + width
                    : middle + Math.Abs(slant) * half;
                return new MouthLayout(
                    items, isReduced, mouth.Sign, width, mouth.Distance + mouth.Sign * start, mouth.Sign * lean,
                    mouth.Distance + mouth.Sign * (front + MarkSizes.StopLineGap), section.EntryLanes,
                    section.ExitLanes);
            }
        }

        /// <summary>
        /// 角の丸みの真ん中より、自分の側に収まる長さ。鋭い角でこれより内へ置くと、隣の口の横断歩道と重なるか、
        /// 交わる道路の車道へ抜けてしまう。
        /// </summary>
        /// <param name="lean">左へ1 m移るごとに増える長さ。</param>
        private double FindClearStart(JunctionArm mouth, double lean)
        {
            JunctionSide leaving = _outline.Sides.Single(side => side.Start == mouth);
            JunctionSide arriving = _outline.Sides.Single(side => side.End == mouth);
            double start = double.NegativeInfinity;
            if (leaving.Bends.Count > 0)
            {
                Check(leaving.Pieces[0], leaving.Pieces[1], leaving.Bends[0], leaving.Pieces[0].End);
            }

            if (arriving.Bends.Count > 0)
            {
                int last = arriving.Bends.Count - 1;
                Check(
                    arriving.Pieces[last], arriving.Pieces[last + 1], arriving.Bends[last],
                    arriving.Pieces[last + 1].Start);
            }

            return start - AllowedOverlap;

            void Check(JunctionEdgePiece before, JunctionEdgePiece after, JunctionBend bend, double own)
            {
                if (!bend.IsCorner)
                {
                    return;
                }

                double leave = before.End - before.Side * bend.Before;
                double arrive = after.Start + after.Side * bend.After;
                var curve = new JunctionCurve(
                    before.At(leave), before.DirectionAt(leave), after.At(arrive), after.DirectionAt(arrive),
                    Math.Min(bend.Before, bend.After));
                PlanPoint center = mouth.Road.Shape.Plan.PointAt(own);
                Vec2 top = curve.PointAt(0.5) - center.Position;
                start = Math.Max(
                    start, mouth.Outward(own) + mouth.Sign * Vec2.Dot(top, center.Direction)
                        - lean * Vec2.Dot(top, center.Direction.Left()));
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
            double at = hasFirst ? first : last;
            double across = Vec2.Dot(edge, along.Left());
            if (Math.Abs(across) < Parallel)
            {
                // 自分の上へまっすぐ折り返す道路では、交わる縁がこの道路と平行になる。
                return (at, 0);
            }

            double slant = Vec2.Dot(edge, along) * mouth.Sign / across;
            return (at - slant * own.Side * half, slant);
        }
    }
}
