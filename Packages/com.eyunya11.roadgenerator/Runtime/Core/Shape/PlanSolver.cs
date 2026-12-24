using System;
using System.Collections.Generic;

namespace RoadGenerator.Core
{
    /// <summary>端の点と角から、直線と曲線をつないだ中心線を作る。</summary>
    public static class PlanSolver
    {
        /// <summary>カーブの内側の端が、円の中心からこれだけは離れるようにする。</summary>
        private const double InnerMargin = 0.5;

        private const double SamePoint = 0.01;
        private const double FlatTurn = 0.5 * Math.PI / 180;
        internal const double SharpestTurn = 178 * Math.PI / 180;
        private const double Tolerance = 1e-6;
        private const double ShortestLine = 1e-9;
        private const double ShortestFreeSide = 0.01;

        /// <summary>細かく直す角で、制御点を角から離せる限度。カーブの長さに対する割合。</summary>
        private const double FarthestHandle = 0.9;

        /// <param name="leftWidth">中心線から左の端までの幅。</param>
        /// <param name="rightWidth">中心線から右の端までの幅。</param>
        public static PlanCurve Solve(
            Vec2 start, IReadOnlyList<RoadCorner> corners, Vec2 end, double leftWidth, double rightWidth)
        {
            var points = new List<Vec2> { start };
            var indexes = new List<int>();
            for (int i = 0; i < corners.Count; i++)
            {
                Vec2 position = corners[i].Position.Plan;
                if ((position - points[points.Count - 1]).Length > SamePoint)
                {
                    points.Add(position);
                    indexes.Add(i);
                }
            }

            while (indexes.Count > 0 && (points[points.Count - 1] - end).Length <= SamePoint)
            {
                points.RemoveAt(points.Count - 1);
                indexes.RemoveAt(indexes.Count - 1);
            }

            points.Add(end);

            var legs = new double[points.Count - 1];
            var directions = new Vec2[legs.Length];
            for (int i = 0; i < legs.Length; i++)
            {
                Vec2 leg = points[i + 1] - points[i];
                legs[i] = leg.Length;
                directions[i] = leg.Length > 0 ? leg.Normalized() : new Vec2(0, 1);
            }

            var solved = new SolvedCorner[indexes.Count];
            var demands = new LegDemand[indexes.Count];
            for (int i = 0; i < solved.Length; i++)
            {
                double turn = Math.Atan2(
                    Vec2.Cross(directions[i], directions[i + 1]), Vec2.Dot(directions[i], directions[i + 1]));
                solved[i] = new SolvedCorner(indexes[i], points[i + 1], turn);
                demands[i] = CreateDemand(corners[indexes[i]], turn, SmallestRadius(turn, leftWidth, rightWidth));
            }

            LegSharing.Allocate(legs, demands);

            var builder = new PlanBuilder(start);
            for (int i = 0; i < solved.Length; i++)
            {
                SolvedCorner corner = solved[i];
                LegDemand demand = demands[i];

                // 折り返しでは、もらった長さの半分で曲げる。残りの直線で、抑えた角度の分のずれを吸収する。
                double tangent = corner.IsFolded ? demand.Before / 2 : demand.Before;
                Vec2 curveStart = points[i + 1] - directions[i] * tangent;
                builder.LineTo(curveStart, directions[i]);
                corner.StartDistance = builder.Length;
                if (Math.Abs(corner.Turn) >= FlatTurn)
                {
                    RoadCorner source = corners[indexes[i]];
                    double smallest = SmallestRadius(corner.Turn, leftWidth, rightWidth);
                    corner.SmallestRadius = smallest;
                    double largest = Math.Min(
                        LegSharing.RoomBefore(legs, demands, i), LegSharing.RoomAfter(legs, demands, i));
                    corner.LargestRadius = largest * tangent / demand.Before / TangentRatio(corner.Turn);
                    if (IsFree(source, corner.Turn))
                    {
                        AddFreeCurve(builder, source, corner, demand, points[i + 1], directions[i], directions[i + 1]);
                        corner.Issue = FindFreeIssue(corner, demand, smallest);
                    }
                    else
                    {
                        AddArc(builder, corner, tangent, directions[i]);
                        corner.RequestedRadius =
                            source.Mode == CornerMode.Fixed ? source.Radius : double.PositiveInfinity;
                        corner.Issue = FindIssue(source, corner.Radius, smallest);
                    }
                }

                corner.EndDistance = builder.Length;
                corner.MiddleDistance = (corner.StartDistance + corner.EndDistance) / 2;
            }

            builder.LineTo(end, directions[directions.Length - 1]);
            return new PlanCurve(builder.Finish(directions[directions.Length - 1]), solved);
        }

        private static LegDemand CreateDemand(RoadCorner corner, double turn, double smallest)
        {
            if (Math.Abs(turn) < FlatTurn)
            {
                return new LegDemand(0, 0, true);
            }

            if (IsFree(corner, turn))
            {
                return new LegDemand(
                    Math.Max(corner.StartLength, ShortestFreeSide), Math.Max(corner.EndLength, ShortestFreeSide), false);
            }

            double wanted = corner.Mode != CornerMode.Fixed
                ? double.PositiveInfinity
                : Math.Max(corner.Radius, smallest) * TangentRatio(turn) * (Math.Abs(turn) > SharpestTurn ? 2 : 1);
            return new LegDemand(wanted, wanted, true);
        }

        private static void AddArc(PlanBuilder builder, SolvedCorner corner, double tangent, Vec2 direction)
        {
            double turn = ClampTurn(corner.Turn);
            corner.Radius = tangent / TangentRatio(turn);
            corner.StartLength = corner.EndLength = tangent;
            double handle = ArcHandle(turn) * corner.Radius;
            corner.StartHandle = corner.EndHandle = Math.Max(0, tangent - handle);
            builder.Arc(direction, corner.Radius, turn);
        }

        private static void AddFreeCurve(
            PlanBuilder builder, RoadCorner source, SolvedCorner corner, LegDemand demand,
            Vec2 position, Vec2 before, Vec2 after)
        {
            corner.StartLength = demand.Before;
            corner.StartHandle = ScaleHandle(source.StartHandle, demand.WantedBefore, demand.Before, corner.Turn);
            corner.EndHandle = ScaleHandle(source.EndHandle, demand.WantedAfter, demand.After, corner.Turn);
            corner.EndLength = demand.After;
            corner.Radius = builder.Curve(
                position - before * corner.StartHandle,
                position + after * corner.EndHandle,
                position + after * corner.EndLength);
            corner.RequestedRadius = BezierSegment.Create(
                0,
                position - before * demand.WantedBefore,
                position - before * ScaleHandle(source.StartHandle, demand.WantedBefore, demand.WantedBefore, corner.Turn),
                position + after * ScaleHandle(source.EndHandle, demand.WantedAfter, demand.WantedAfter, corner.Turn),
                position + after * demand.WantedAfter).SmallestRadius;
        }

        /// <summary>制御点を、使える長さに合わせて縮める。カーブの端に重なるとつなぎ目が折れるので、手前で止める。</summary>
        private static double ScaleHandle(double handle, double wanted, double given, double turn)
        {
            return Math.Max(0, Math.Min(wanted * FarthestHandleShare(turn), handle)) * given / wanted;
        }

        /// <summary>カーブの長さに対する、制御点を置ける上限。</summary>
        internal static double FarthestHandleShare(double turn)
        {
            double onArc = 1 - ArcHandle(ClampTurn(turn)) / TangentRatio(turn);
            return Math.Max(FarthestHandle, onArc);
        }

        /// <summary>半径1の円弧で、カーブの端から制御点までの長さ。</summary>
        private static double ArcHandle(double turn) => 4.0 / 3 * Math.Tan(Math.Abs(turn) / 4);

        /// <summary>制御点で決める角か。折り返しに近い角では、制御点を使わずに円弧で曲げる。</summary>
        private static bool IsFree(RoadCorner corner, double turn) =>
            corner.Mode == CornerMode.Free && Math.Abs(turn) <= SharpestTurn;

        private static CornerIssue FindFreeIssue(SolvedCorner corner, LegDemand demand, double smallest)
        {
            if (corner.Radius < smallest - Tolerance)
            {
                return CornerIssue.Pinched;
            }

            bool isShort = demand.Before < demand.WantedBefore - Tolerance || demand.After < demand.WantedAfter - Tolerance;
            return isShort ? CornerIssue.Shortened : CornerIssue.None;
        }

        private static CornerIssue FindIssue(RoadCorner corner, double radius, double smallest)
        {
            if (radius < smallest - Tolerance)
            {
                return CornerIssue.Pinched;
            }

            if (corner.Mode != CornerMode.Fixed)
            {
                return CornerIssue.None;
            }

            if (corner.Radius < smallest - Tolerance)
            {
                return CornerIssue.Widened;
            }

            return radius < corner.Radius - Tolerance ? CornerIssue.Shortened : CornerIssue.None;
        }

        private static double SmallestRadius(double turn, double leftWidth, double rightWidth) =>
            (turn > 0 ? leftWidth : rightWidth) + InnerMargin;

        /// <summary>半径1のとき、角から曲線の始まりまでの長さ。</summary>
        private static double TangentRatio(double turn) => Math.Tan(Math.Abs(ClampTurn(turn)) / 2);

        /// <summary>折り返しに近い角は、円弧で結べる角度に抑える。</summary>
        private static double ClampTurn(double turn) => Math.Max(-SharpestTurn, Math.Min(SharpestTurn, turn));

        /// <summary>部品を順につなぐ。</summary>
        private sealed class PlanBuilder
        {
            private readonly List<PlanSegment> _segments = new List<PlanSegment>();
            private Vec2 _position;

            public PlanBuilder(Vec2 start)
            {
                _position = start;
            }

            public double Length { get; private set; }

            /// <param name="direction">元の直線の向き。折り返しに近い角のあとだけ、実際の向きとずれる。</param>
            public void LineTo(Vec2 end, Vec2 direction)
            {
                Vec2 line = end - _position;
                double length = line.Length;
                if (length > ShortestLine)
                {
                    bool isOnLeg = Math.Abs(Vec2.Cross(direction, line)) < Tolerance && Vec2.Dot(direction, line) > 0;
                    Add(new LineSegment(Length, _position, isOnLeg ? direction : line.Normalized(), length));
                }

                _position = end;
            }

            public void Arc(Vec2 direction, double radius, double turn)
            {
                if (radius * Math.Abs(turn) > ShortestLine)
                {
                    var arc = new ArcSegment(Length, _position, direction, radius, turn);
                    Add(arc);
                    _position = arc.PointAt(arc.Length).Position;
                }
            }

            /// <returns>いちばん急な所の半径。</returns>
            public double Curve(Vec2 startHandle, Vec2 endHandle, Vec2 end)
            {
                BezierSegment curve = BezierSegment.Create(Length, _position, startHandle, endHandle, end);
                Add(curve);
                _position = end;
                return curve.SmallestRadius;
            }

            public IReadOnlyList<PlanSegment> Finish(Vec2 direction)
            {
                if (_segments.Count == 0)
                {
                    Add(new LineSegment(0, _position, direction, 0));
                }

                return _segments;
            }

            private void Add(PlanSegment segment)
            {
                _segments.Add(segment);
                Length = segment.EndDistance;
            }
        }
    }
}
