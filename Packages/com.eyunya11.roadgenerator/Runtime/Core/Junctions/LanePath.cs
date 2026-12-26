using System;
using System.Collections.Generic;
using System.Linq;

namespace RoadGenerator.Core
{
    /// <summary>交差点の中を、車線の中央から中央へ通る線を作る。</summary>
    internal static class LanePath
    {
        /// <summary>点の間隔の目安（m）。曲線では、これより広がる所がある。</summary>
        private const double Step = 0.5;

        /// <summary>
        /// 延ばした線の交わる所から、口までに余裕があれば、曲がり始めをこれだけ離す（m）。浅い角では、
        /// <see cref="ShallowRadius"/> の円になる長さまでにする。
        /// </summary>
        private const double LongestSetback = 3;

        private const double ShallowRadius = 5;

        /// <summary>急な曲線で、点の間に曲がる角度の目安。</summary>
        private const double LargestTurnStep = 5 * Math.PI / 180;

        // 車道からはみ出したときに試す、曲がり始めと終わりを寄せる割合と、曲がる所の長さの上限。
        // 割合は、正なら口へ、負なら道路の集まる場所へ寄せる。
        private static readonly double[] Shifts = { 0, 0.5, 1, -0.5, -1 };
        private static readonly double[] LongestReaches = { double.PositiveInfinity, 4, 2.5, 1.5 };

        private const double SamePoint = 1e-6;
        private const double Parallel = 1e-3;

        /// <param name="fromLeft">入る車線の中央の、中心線から左への位置。</param>
        /// <param name="toLeft">出る車線の中央の、中心線から左への位置。</param>
        /// <returns>車道からはみ出さないもの。なければ、はみ出す点がいちばん少ないもの。</returns>
        public static IReadOnlyList<Vec3> Create(
            JunctionOutline outline, JunctionGround ground, JunctionArm from, double fromLeft, JunctionArm to,
            double toLeft)
        {
            double start = outline.MouthDistance(from);
            double end = outline.MouthDistance(to);
            if (MouthGroups.IsThrough(outline.Mouths, from, to))
            {
                var points = new List<Vec3>();
                AddAlong(points, from.Road, start, fromLeft, end, toLeft);
                return ground.Drop(points).Points;
            }

            (IReadOnlyList<Vec3> Points, int Outside) best = (null, int.MaxValue);
            foreach ((double reach, double startShift, double endShift) in
                from reach in LongestReaches from first in Shifts from second in Shifts select (reach, first, second))
            {
                (IReadOnlyList<Vec3> Points, int Outside) path = ground.Drop(CreateTurn(
                    outline, from, (start, fromLeft, startShift), to, (end, toLeft, endShift), reach));
                if (path.Outside < best.Outside)
                {
                    best = path;
                }

                if (best.Outside == 0)
                {
                    break;
                }
            }

            return best.Points;
        }

        private static List<Vec3> CreateTurn(
            JunctionOutline outline, JunctionArm from, (double Distance, double Left, double Shift) start,
            JunctionArm to, (double Distance, double Left, double Shift) end, double longestReach)
        {
            var points = new List<Vec3>();
            List<Leg> legs = FindLegs(outline, from, to);
            Leg first = legs[0];
            Leg last = legs[legs.Count - 1];
            first.Start = start.Distance;
            first.Left = start.Left;
            first.End += ((start.Shift > 0 ? first.Start : from.Distance) - first.End) * Math.Abs(start.Shift);
            last.End = end.Distance;
            last.Left = end.Left;
            last.Start += ((end.Shift > 0 ? last.End : to.Distance) - last.Start) * Math.Abs(end.Shift);
            for (int i = 1; i < legs.Count && start.Shift == 0 && end.Shift == 0; i++)
            {
                Widen(legs[i - 1], legs[i]);
            }

            for (int i = 0; i < legs.Count; i++)
            {
                if (i > 0)
                {
                    AddCurve(points, legs[i - 1], legs[i], longestReach);
                }

                AddAlong(points, legs[i].Road, legs[i].Start, legs[i].Left, legs[i].End, legs[i].Left);
            }

            return points;
        }

        /// <summary>1本の道路に沿って進む区間。区間の間で曲がる。</summary>
        private sealed class Leg
        {
            public JunctionRoad Road { get; set; }

            /// <summary>終点へ向かって進むなら1、始点へ向かうなら-1。</summary>
            public int Sign { get; set; }

            /// <summary>道路に沿った距離。</summary>
            public double Start { get; set; }

            public double End { get; set; }

            /// <summary>中心線から左への位置。</summary>
            public double Left { get; set; }
        }

        /// <summary>縁石が曲がり始める所までは道路に沿い、そこで曲がる。</summary>
        private static List<Leg> FindLegs(JunctionOutline outline, JunctionArm from, JunctionArm to)
        {
            bool isLeft = MouthGroups.IsOnLeft(from, to);
            (JunctionEdgePiece Own, JunctionEdgePiece Next) first = PiecesOf(from, isLeft);
            (JunctionEdgePiece Own, JunctionEdgePiece Next) second = PiecesOf(to, !isLeft);
            var leaving = new Leg { Road = from.Road, Sign = -from.Sign, End = InnerEnd(from, first.Own) };
            var arriving = new Leg { Road = to.Road, Sign = to.Sign, Start = InnerEnd(to, second.Own) };
            var legs = new List<Leg> { leaving, arriving };

            // いくつもの場所がまとまった交差点では、枝道のすぐ近くで曲がる。
            if (first.Next?.Road == to.Road)
            {
                arriving.Start = InnerEnd(to, first.Next);
            }
            else if (second.Next?.Road == from.Road)
            {
                leaving.End = InnerEnd(from, second.Next);
            }
            else if (first.Next != null && first.Next == second.Next)
            {
                // 隣の枝道へは、間の道路を通って行く。
                JunctionEdgePiece edge = first.Next;
                int sign = isLeft ? edge.Side : -edge.Side;
                IReadOnlyList<(double Left, double Right)> lanes =
                    new MouthSection(edge.Road, (edge.Start + edge.End) / 2, sign).ExitLanes;
                if (lanes.Count > 0)
                {
                    (double left, double right) = lanes[isLeft ? 0 : lanes.Count - 1];
                    legs.Insert(1, new Leg
                    {
                        Road = edge.Road,
                        Sign = sign,
                        Start = isLeft ? edge.Start : edge.End,
                        End = isLeft ? edge.End : edge.Start,
                        Left = (left + right) / 2,
                    });
                }
            }

            return legs;

            // 口の縁と、角の先の縁。口から内を見て左か右のもの。その側に角がなければ、反対側のもの。
            (JunctionEdgePiece Own, JunctionEdgePiece Next) PiecesOf(JunctionArm mouth, bool isOnLeft)
            {
                List<JunctionEdgePiece> after = outline.Sides.Single(side => side.Start == mouth).Pieces;
                List<JunctionEdgePiece> before = outline.Sides.Single(side => side.End == mouth).Pieces;
                return (isOnLeft && after.Count > 1) || before.Count == 1
                    ? (after[0], after.Count > 1 ? after[1] : null)
                    : (before[before.Count - 1], before[before.Count - 2]);
            }

            // 縁の両端のうち、口から遠いほう。口より外にはしない。
            double InnerEnd(JunctionArm mouth, JunctionEdgePiece piece)
            {
                double outward = Math.Min(mouth.Outward(piece.Start), mouth.Outward(piece.End));
                return mouth.Distance + mouth.Sign * Math.Min(outward, mouth.Outward(outline.MouthDistance(mouth)));
            }
        }

        /// <summary>曲がり方が急になりすぎないように、曲がり始めを手前に、終わりを先にする。</summary>
        private static void Widen(Leg before, Leg after)
        {
            (Vec3 start, Vec2 startDirection) = PlaceOn(before, before.End);
            (Vec3 end, Vec2 endDirection) = PlaceOn(after, after.Start);
            if (!TryMeet(start.Plan, startDirection, end.Plan, endDirection, out double toMeet, out double fromMeet))
            {
                return;
            }

            double shortest = SetbackFor(startDirection, endDirection);
            before.End -= before.Sign * Math.Min(
                Math.Max(0, shortest - toMeet), Math.Max(0, (before.End - before.Start) * before.Sign));
            after.Start += after.Sign * Math.Min(
                Math.Max(0, shortest - fromMeet), Math.Max(0, (after.End - after.Start) * after.Sign));
        }

        private static double SetbackFor(Vec2 startDirection, Vec2 endDirection)
        {
            double turn = Math.Acos(Math.Max(-1, Math.Min(1, Vec2.Dot(startDirection, endDirection))));
            return Math.Min(LongestSetback, ShallowRadius * Math.Tan(turn / 2));
        }

        /// <summary>両端からまっすぐ延ばした線が交わるまでの、進む向きに測った長さ。</summary>
        private static bool TryMeet(
            Vec2 start, Vec2 startDirection, Vec2 end, Vec2 endDirection, out double toMeet, out double fromMeet)
        {
            double cross = Vec2.Cross(startDirection, endDirection);
            bool meets = Math.Abs(cross) > Parallel;
            toMeet = meets ? Vec2.Cross(end - start, endDirection) / cross : 0;
            fromMeet = meets ? Vec2.Cross(startDirection, end - start) / cross : 0;
            return meets;
        }

        private static void AddAlong(
            List<Vec3> points, JunctionRoad road, double start, double startLeft, double end, double endLeft)
        {
            int count = Math.Max(1, (int)Math.Ceiling(Math.Abs(end - start) / Step));
            for (int i = 0; i <= count; i++)
            {
                double t = (double)i / count;
                double left = startLeft + (endLeft - startLeft) * JunctionCurve.Ease(t);
                Add(points, PointAt(road, start + (end - start) * t, left));
            }
        }

        private static void AddCurve(List<Vec3> points, Leg before, Leg after, double longestReach)
        {
            (Vec3 start, Vec2 startDirection) = PlaceOn(before, before.End);
            (Vec3 end, Vec2 endDirection) = PlaceOn(after, after.Start);
            double reach = longestReach;
            if (TryMeet(start.Plan, startDirection, end.Plan, endDirection, out double toMeet, out double fromMeet)
                && Math.Min(toMeet, fromMeet) > SetbackFor(startDirection, endDirection) / 2)
            {
                // 長いほうは、短いほうと同じ長さになるまで、まっすぐ延ばす。円に近い曲線になる。
                reach = Math.Min(longestReach, Math.Min(toMeet, fromMeet));
                Vec3 turnStart = start + new Vec3(startDirection * (toMeet - reach), 0);
                Vec3 turnEnd = end - new Vec3(endDirection * (fromMeet - reach), 0);
                AddLine(points, start, turnStart);
                AddBend(points, turnStart, startDirection, turnEnd, endDirection, reach);
                AddLine(points, turnEnd, end);
                return;
            }

            AddBend(points, start, startDirection, end, endDirection, reach);
        }

        private static void AddLine(List<Vec3> points, Vec3 start, Vec3 end)
        {
            int count = Math.Max(1, (int)Math.Ceiling((end - start).Length / Step));
            for (int i = 0; i <= count; i++)
            {
                Add(points, start + (end - start) * ((double)i / count));
            }
        }

        /// <param name="reach">曲線が越えないようにする長さ。なければ無限大。</param>
        private static void AddBend(
            List<Vec3> points, Vec3 start, Vec2 startDirection, Vec3 end, Vec2 endDirection, double reach)
        {
            var curve = new JunctionCurve(start.Plan, startDirection, end.Plan, endDirection, reach);
            double length = Enumerable.Range(0, 16)
                .Sum(i => (curve.PointAt((i + 1) / 16.0) - curve.PointAt(i / 16.0)).Length);
            int count = Math.Max(
                1, (int)Math.Ceiling(Math.Max(length / Step, Math.Abs(curve.Turn) / LargestTurnStep)));
            for (int i = 0; i <= count; i++)
            {
                double t = (double)i / count;
                Add(points, new Vec3(curve.PointAt(t), start.Y + (end.Y - start.Y) * t));
            }
        }

        private static (Vec3 Point, Vec2 Direction) PlaceOn(Leg leg, double distance) =>
            (PointAt(leg.Road, distance, leg.Left), leg.Road.Shape.PointAt(distance).Direction * leg.Sign);

        private static Vec3 PointAt(JunctionRoad road, double distance, double left)
        {
            RoadPoint point = road.Shape.PointAt(distance);
            return new Vec3(
                point.Position.Plan + point.Direction.Left() * left,
                point.Position.Y + road.LayoutAt(distance).HeightAt(left));
        }

        private static void Add(List<Vec3> points, Vec3 point)
        {
            if (points.Count == 0 || (point - points[points.Count - 1]).Length > SamePoint)
            {
                points.Add(point);
            }
        }
    }
}
