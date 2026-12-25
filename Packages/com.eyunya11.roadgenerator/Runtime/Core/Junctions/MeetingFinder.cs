using System;
using System.Collections.Generic;
using System.Linq;

namespace RoadGenerator.Core
{
    /// <summary>2本の道路の中心線が交わる所を探す。端でつながっている所は、数えない。</summary>
    public static class MeetingFinder
    {
        /// <summary>道路の端に、これより近い交点は数えない（m）。端が、ちょうど中心線の上にあるだけのため。</summary>
        private const double AtEnd = 0.01;

        /// <summary>つながっている端から、ここまでの交点は、そのつながりとみなす（m）。</summary>
        private const double AtConnection = 0.5;

        private const double SamePlace = 0.1;
        private const double SmallStep = 1e-9;

        /// <summary>向きの差がこれ以下の線は、平行とみなす（rad）。計算の誤差で、交わって見えることがある。</summary>
        private const double Parallel = 1e-6;
        private const int Steps = 12;

        /// <param name="secondRoadId"><paramref name="firstRoadId"/> と同じなら、自分自身との交わりを探す。</param>
        /// <returns>1本目に沿った順。</returns>
        public static IReadOnlyList<RoadMeeting> Find(RoadIndex index, int firstRoadId, int secondRoadId)
        {
            RoadShape first = index.Shape(firstRoadId);
            RoadShape second = index.Shape(secondRoadId);
            var meetings = new List<RoadMeeting>();
            if (first == null || second == null)
            {
                return meetings;
            }

            bool isSelf = firstRoadId == secondRoadId;
            IReadOnlyList<double> firstDistances = index.Samples(firstRoadId);
            IReadOnlyList<double> secondDistances = index.Samples(secondRoadId);
            Vec2[] firstPoints = PointsOf(first, firstDistances);
            Vec2[] secondPoints = isSelf ? firstPoints : PointsOf(second, secondDistances);
            for (int i = 1; i < firstPoints.Length; i++)
            {
                for (int j = isSelf ? i + 2 : 1; j < secondPoints.Length; j++)
                {
                    if (!TryCross(
                        firstPoints[i - 1], firstPoints[i], secondPoints[j - 1], secondPoints[j],
                        out double a, out double b))
                    {
                        continue;
                    }

                    RoadMeeting meeting = Refine(
                        first.Plan, firstDistances[i - 1] + (firstDistances[i] - firstDistances[i - 1]) * a,
                        second.Plan, secondDistances[j - 1] + (secondDistances[j] - secondDistances[j - 1]) * b);
                    if (IsPassing(first, meeting.FirstDistance) && IsPassing(second, meeting.SecondDistance)
                        && !IsConnected(index.Network, firstRoadId, first, secondRoadId, second, meeting)
                        && !meetings.Any(other => IsSame(other, meeting)))
                    {
                        meetings.Add(meeting);
                    }
                }
            }

            return meetings.OrderBy(meeting => meeting.FirstDistance).ToArray();
        }

        private static Vec2[] PointsOf(RoadShape shape, IReadOnlyList<double> distances) =>
            distances.Select(distance => shape.Plan.PointAt(distance).Position).ToArray();

        /// <param name="a">1本目の線の、どこで交わるか。0から1。</param>
        internal static bool TryCross(Vec2 start, Vec2 end, Vec2 otherStart, Vec2 otherEnd, out double a, out double b)
        {
            Vec2 line = end - start;
            Vec2 other = otherEnd - otherStart;
            double scale = Vec2.Cross(line, other);
            a = Vec2.Cross(otherStart - start, other) / scale;
            b = Vec2.Cross(otherStart - start, line) / scale;

            return Math.Abs(scale) > Parallel * line.Length * other.Length && a >= 0 && a <= 1 && b >= 0 && b <= 1;
        }

        /// <summary>折れ線で見つけた交点を、本当の中心線の交点へ寄せる。</summary>
        private static RoadMeeting Refine(PlanCurve first, double a, PlanCurve second, double b)
        {
            for (int step = 0; step < Steps; step++)
            {
                PlanPoint p = first.PointAt(a);
                PlanPoint q = second.PointAt(b);
                double scale = Vec2.Cross(p.Direction, q.Direction);
                Vec2 gap = q.Position - p.Position;
                double forward = Vec2.Cross(gap, q.Direction) / scale;
                double otherForward = Vec2.Cross(gap, p.Direction) / scale;
                if (!Vec3.IsNumber(forward) || !Vec3.IsNumber(otherForward))
                {
                    break;
                }

                a = Clamp(a + forward, first.Length);
                b = Clamp(b + otherForward, second.Length);
                if (Math.Abs(forward) < SmallStep && Math.Abs(otherForward) < SmallStep)
                {
                    break;
                }
            }

            PlanPoint found = first.PointAt(a);
            Vec2 direction = second.PointAt(b).Direction;
            double angle = Math.Atan2(
                Math.Abs(Vec2.Cross(found.Direction, direction)), Math.Abs(Vec2.Dot(found.Direction, direction)));
            return new RoadMeeting(a, b, found.Position, angle);
        }

        private static double Clamp(double distance, double length) => Math.Max(0, Math.Min(length, distance));

        private static bool IsPassing(RoadShape shape, double distance) =>
            distance > AtEnd && distance < shape.Length - AtEnd;

        private static bool IsSame(RoadMeeting a, RoadMeeting b) =>
            Math.Abs(a.FirstDistance - b.FirstDistance) < SamePlace
            && Math.Abs(a.SecondDistance - b.SecondDistance) < SamePlace;

        /// <summary>端の点を共有しているか、片方の端がもう一方の途中に付いている所か。</summary>
        private static bool IsConnected(
            RoadNetwork network, int firstId, RoadShape first, int secondId, RoadShape second, RoadMeeting meeting)
        {
            RoadNode firstEnd = EndNear(network, firstId, first, meeting.FirstDistance);
            RoadNode secondEnd = EndNear(network, secondId, second, meeting.SecondDistance);
            return firstEnd?.OnRoadId == secondId || secondEnd?.OnRoadId == firstId
                || (firstEnd != null && firstEnd == secondEnd);
        }

        /// <returns>近くに端がなければ null。</returns>
        private static RoadNode EndNear(RoadNetwork network, int roadId, RoadShape shape, double distance)
        {
            Road road = network.FindRoad(roadId);
            return distance < AtConnection ? network.FindNode(road.StartNodeId)
                : distance > shape.Length - AtConnection ? network.FindNode(road.EndNodeId)
                : null;
        }
    }
}
