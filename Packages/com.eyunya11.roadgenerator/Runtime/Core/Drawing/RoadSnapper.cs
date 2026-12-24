using System;
using System.Collections.Generic;
using System.Linq;

namespace RoadGenerator.Core
{
    /// <summary>
    /// 次の点を、近くの道路や案内線に合わせる。止めていないものの中から、強いものを自動で選ぶ。
    /// </summary>
    public static class RoadSnapper
    {
        private const double PointReach = 1.3;
        private const double CircleReach = 0.8;
        private const double LineReachExtra = 0.5;

        /// <summary>平行と直角の相手にする道路までの距離。</summary>
        private const double ParallelReach = 70;
        private const int ParallelCount = 3;

        /// <summary>延長線を使う、端からの距離。</summary>
        private const double ExtensionReach = 200;

        /// <summary>マウスが載っている道路と、同じ高さとみなす差。</summary>
        private const double SameLevel = 2;

        private const double ShortestSquare = 1;
        private const double ShortestStep = 0.5;
        private const double SamePoint = 0.01;
        private const double Tie = 1e-6;
        private static readonly double SameDirection = Math.Sin(0.5 * Math.PI / 180);
        private static readonly double SmallestCrossing = Math.Sin(10 * Math.PI / 180);

        // 数の小さいほうが勝つ。
        private enum Rank
        {
            End,
            OnRoad,
            Crossing,
            Middle,
            Line,
            Circle,
        }

        public static SnapResult Snap(RoadIndex index, SnapQuery query)
        {
            double height = query.Ground.Y + query.HeightOffset;
            if (query.IsFree)
            {
                return new SnapResult { Position = new Vec3(query.Ground.Plan, height) };
            }

            bool isOnRoad = index.TryPick(query.Ray, out RoadHit hit)
                && hit.RayDistance <= query.Ray.DistanceTo(query.Ground);
            double? level = isOnRoad ? hit.Position.Y : (double?)null;

            // 道路の途中に吸い付かないなら、道路の上でも、その下の地面を指しているとみなす。
            isOnRoad &= query.IsOn(SnapKind.RoadMiddle);
            Vec3 aim = isOnRoad ? query.Ray.PointAt(hit.RayDistance) : query.Ground;
            double reach = query.ReachAt(query.Ray.DistanceTo(aim));
            var best = new Choice(aim.Plan);

            // 引き始めは、置いた点がまだない。
            Vec2? last = query.Points.Count > 0 ? query.Points[query.Points.Count - 1].Plan : (Vec2?)null;
            Vec2? previous = query.Points.Count > 1 ? query.Points[query.Points.Count - 2].Plan : (Vec2?)null;
            List<Line> lines = Lines(index, query, aim.Plan, last, previous)
                .Where(line => line.GapTo(aim.Plan) <= reach * PointReach && line.IsAhead(aim.Plan))
                .ToList();

            if (query.IsOn(SnapKind.RoadEnd))
            {
                FindEnds(index, query, level, best);
            }

            if (query.IsOn(SnapKind.RoadMiddle))
            {
                FindRoads(index, query, reach, level, last, lines, best);
            }

            if (best.Result != null && isOnRoad)
            {
                // 道路の上を指しているのに、つながらない点や、橋の下の地面の点を選ばない。
                return best.Result;
            }

            FindCrossings(reach, height, lines, best);
            foreach (Line line in lines)
            {
                double along = Math.Round(Vec2.Dot(aim.Plan - line.Origin, line.Direction));
                best.Offer(Rank.Line, reach + LineReachExtra, line.PointAt(along), height, line.Kind, line);
            }

            if (last != null && previous != null && query.IsOn(SnapKind.SameLength))
            {
                FindSameLength(reach, height, last.Value, previous.Value, lines, best);
            }

            return best.Result ?? new SnapResult { Position = new Vec3(RoundLength(last, aim.Plan), height) };
        }

        /// <summary>案内線の候補。同じ所から同じ向きに出る線は、先のものだけにする。</summary>
        private static List<Line> Lines(
            RoadIndex index, SnapQuery query, Vec2 aim, Vec2? last, Vec2? previous)
        {
            var lines = new List<Line>();
            if (last != null)
            {
                Vec2 origin = last.Value;
                Vec2? direction = previous != null ? (origin - previous.Value).Normalized() : query.StartDirection;
                if (direction != null)
                {
                    Add(direction.Value, SnapKind.Straight, true);
                    Add(direction.Value.Left(), SnapKind.Square, false);
                }

                List<Vec2> roads = NearDirections(index, origin).ToList();
                foreach (Vec2 road in roads)
                {
                    Add(road, SnapKind.Parallel, false);
                    Add(road.Left(), SnapKind.ParallelSquare, false);
                }

                if (direction != null)
                {
                    Add(direction.Value.Rotate(Math.PI / 4), SnapKind.Diagonal, false);
                    Add(direction.Value.Rotate(-Math.PI / 4), SnapKind.Diagonal, false);
                }

                if (direction == null && roads.Count == 0)
                {
                    Add(new Vec2(1, 0), SnapKind.AxisX, false);
                    Add(new Vec2(0, 1), SnapKind.AxisZ, false);
                }

                void Add(Vec2 line, SnapKind kind, bool isRay)
                {
                    if (query.IsOn(kind) && !lines.Any(other => Math.Abs(Vec2.Cross(other.Direction, line)) < SameDirection))
                    {
                        lines.Add(new Line(origin, line, kind, isRay));
                    }
                }
            }

            if (!query.IsOn(SnapKind.Extension))
            {
                return lines;
            }

            lines.AddRange(
                from id in index.Near(aim, ExtensionReach)
                from end in Ends(index.Shape(id))
                where (end.Position.Plan - aim).Length <= ExtensionReach
                    && (last == null || (end.Position.Plan - last.Value).Length > SamePoint)
                select new Line(end.Position.Plan, end.Direction, SnapKind.Extension, true));
            return lines;
        }

        private static IEnumerable<Vec2> NearDirections(RoadIndex index, Vec2 position) => (
            from id in index.Near(position, ParallelReach)
            let shape = index.Shape(id)
            let nearest = shape.Plan.Nearest(position)
            where nearest.Gap <= ParallelReach
            orderby nearest.Gap, id
            select shape.Plan.PointAt(nearest.Distance).Direction).Take(ParallelCount);

        /// <summary>両端の位置と、道路の外へ向かう向き。</summary>
        private static (Vec3 Position, Vec2 Direction)[] Ends(RoadShape shape)
        {
            RoadPoint start = shape.PointAt(0);
            RoadPoint end = shape.PointAt(shape.Length);
            return new[] { (start.Position, start.Direction * -1), (end.Position, end.Direction) };
        }

        // 高架の端は、地面に当たった位置から離れて見えるので、光線との離れで比べる。
        /// <param name="level">マウスが載っている道路の高さ。載っていなければ null。</param>
        private static void FindEnds(RoadIndex index, SnapQuery query, double? level, Choice best)
        {
            double bestGap = double.PositiveInfinity;
            double bestDepth = double.PositiveInfinity;
            foreach (int id in index.Network.Roads.Select(road => road.Id).Distinct())
            {
                RoadShape shape = index.Shape(id);
                if (shape == null)
                {
                    continue;
                }

                foreach ((Vec3 position, Vec2 direction) in Ends(shape))
                {
                    double gap = query.Ray.GapTo(position);
                    double depth = query.Ray.DistanceTo(position);
                    bool isHidden = level != null && position.Y < level.Value - SameLevel;
                    if (isHidden || gap > query.ReachAt(depth) * PointReach)
                    {
                        continue;
                    }

                    if (gap < bestGap - Tie || (gap <= bestGap + Tie && depth < bestDepth - Tie))
                    {
                        bestGap = gap;
                        bestDepth = depth;
                        best.Take(Rank.End, gap, position, SnapKind.RoadEnd, id, direction);
                    }
                }
            }
        }

        /// <param name="level">マウスが載っている道路の高さ。載っていなければ null。</param>
        private static void FindRoads(
            RoadIndex index, SnapQuery query, double reach, double? level, Vec2? last, List<Line> lines, Choice best)
        {
            double pointReach = reach * PointReach;
            foreach (int id in index.Near(best.Aim, Math.Max(ParallelReach, pointReach)).ToArray())
            {
                RoadShape shape = index.Shape(id);
                PlanNearest nearest = shape.Plan.Nearest(best.Aim);
                double middleReach = Math.Max(index.HalfWidth(id), reach);
                if (nearest.Gap > middleReach + pointReach)
                {
                    continue;
                }

                Offer(Rank.Middle, middleReach, nearest.Distance, SnapKind.RoadMiddle, null);
                IReadOnlyList<double> samples = index.Samples(id);
                if (last != null && query.IsOn(SnapKind.RoadSquare))
                {
                    foreach (double distance in Crossings(shape, samples, FromFoot))
                    {
                        Vec2 foot = shape.Plan.PointAt(distance).Position;
                        if ((foot - last.Value).Length > ShortestSquare)
                        {
                            var line = new Line(
                                last.Value, (foot - last.Value).Normalized(), SnapKind.RoadSquare, true);
                            Offer(Rank.OnRoad, pointReach, distance, SnapKind.RoadSquare, line);
                        }
                    }
                }

                foreach (Line line in lines)
                {
                    foreach (double distance in Crossings(
                        shape, samples, point => Vec2.Cross(line.Direction, point.Position - line.Origin)))
                    {
                        if (line.IsAhead(shape.Plan.PointAt(distance).Position))
                        {
                            Offer(Rank.OnRoad, pointReach, distance, line.Kind, line);
                        }
                    }
                }

                double FromFoot(PlanPoint point) => Vec2.Dot(point.Direction, point.Position - last.Value);

                void Offer(Rank rank, double limit, double distance, SnapKind kind, Line line)
                {
                    RoadPoint point = shape.PointAt(distance);

                    // 上下に重なる道路から、見えているほうを選ぶ。
                    bool isSeen = level != null
                        ? Math.Abs(point.Position.Y - level.Value) <= SameLevel
                        : query.Ray.GapTo(point.Position) <= limit;
                    if (isSeen)
                    {
                        best.Offer(rank, limit, point.Position.Plan, point.Position.Y, kind, line, id, point.Direction);
                    }
                }
            }
        }

        /// <summary>道路に沿って進んだとき、値の正負が入れ替わる所。</summary>
        private static IEnumerable<double> Crossings(
            RoadShape shape, IReadOnlyList<double> samples, Func<PlanPoint, double> value)
        {
            for (int i = 1; i < samples.Count; i++)
            {
                double low = samples[i - 1];
                double high = samples[i];
                bool isLowPositive = value(shape.Plan.PointAt(low)) > 0;
                if (isLowPositive == value(shape.Plan.PointAt(high)) > 0)
                {
                    continue;
                }

                for (int step = 0; step < 50; step++)
                {
                    double middle = (low + high) / 2;
                    if (value(shape.Plan.PointAt(middle)) > 0 == isLowPositive)
                    {
                        low = middle;
                    }
                    else
                    {
                        high = middle;
                    }
                }

                yield return high;
            }
        }

        private static void FindCrossings(double reach, double height, List<Line> lines, Choice best)
        {
            for (int i = 0; i < lines.Count; i++)
            {
                for (int j = i + 1; j < lines.Count; j++)
                {
                    Line a = lines[i];
                    Line b = lines[j];
                    double cross = Vec2.Cross(a.Direction, b.Direction);
                    if (Math.Abs(cross) < SmallestCrossing || (a.Origin - b.Origin).Length <= SamePoint)
                    {
                        continue;
                    }

                    Vec2 point = a.PointAt(Vec2.Cross(b.Origin - a.Origin, b.Direction) / cross);
                    if (a.IsAhead(point) && b.IsAhead(point))
                    {
                        best.Offer(Rank.Crossing, reach * PointReach, point, height, a.Kind, a, second: b);
                    }
                }
            }
        }

        private static void FindSameLength(
            double reach, double height, Vec2 last, Vec2 previous, List<Line> lines, Choice best)
        {
            double length = (last - previous).Length;
            foreach (Line line in lines.Where(line => (line.Origin - last).Length <= SamePoint))
            {
                foreach (double along in new[] { length, -length })
                {
                    Vec2 point = line.PointAt(along);
                    if (line.IsAhead(point))
                    {
                        best.Offer(
                            Rank.Crossing, reach * PointReach, point, height, line.Kind, line,
                            secondKind: SnapKind.SameLength);
                    }
                }
            }

            Vec2 toAim = best.Aim - last;
            if (toAim.Length > SamePoint)
            {
                best.Offer(
                    Rank.Circle, reach * CircleReach, last + toAim.Normalized() * length, height,
                    SnapKind.SameLength, null);
            }
        }

        private static Vec2 RoundLength(Vec2? last, Vec2 aim)
        {
            if (last == null || (aim - last.Value).Length <= ShortestStep)
            {
                return aim;
            }

            Vec2 line = aim - last.Value;
            return last.Value + line.Normalized() * Math.Round(line.Length);
        }

        private sealed class Line
        {
            private readonly bool _isRay;

            public Line(Vec2 origin, Vec2 direction, SnapKind kind, bool isRay)
            {
                Origin = origin;
                Direction = direction;
                Kind = kind;
                _isRay = isRay;
            }

            public Vec2 Origin { get; }

            public Vec2 Direction { get; }

            public SnapKind Kind { get; }

            public Vec2 PointAt(double along) => Origin + Direction * along;

            public double GapTo(Vec2 point) => Math.Abs(Vec2.Cross(Direction, point - Origin));

            public bool IsAhead(Vec2 point) => !_isRay || Vec2.Dot(Direction, point - Origin) > 0;
        }

        /// <summary>今までに見つかった中で、いちばんよい候補。</summary>
        private sealed class Choice
        {
            private Rank _rank;
            private double _gap;

            public Choice(Vec2 aim) => Aim = aim;

            /// <summary>マウスが指している所。</summary>
            public Vec2 Aim { get; }

            public SnapResult Result { get; private set; }

            public void Offer(
                Rank rank, double reach, Vec2 point, double height, SnapKind kind, Line line,
                int roadId = 0, Vec2? roadDirection = null, Line second = null, SnapKind secondKind = SnapKind.None)
            {
                double gap = (point - Aim).Length;
                bool isBetter = Result == null || rank < _rank || (rank == _rank && gap < _gap - Tie);
                if (gap <= reach && isBetter)
                {
                    Take(rank, gap, new Vec3(point, height), kind, roadId, roadDirection);
                    Result.Second = second?.Kind ?? secondKind;
                    Result.Guides = new[] { line, second }.Where(used => used != null)
                        .Select(used => new SnapGuide(used.Origin, used.Direction)).ToArray();
                }
            }

            public void Take(Rank rank, double gap, Vec3 position, SnapKind kind, int roadId, Vec2? roadDirection)
            {
                _rank = rank;
                _gap = gap;
                Result = new SnapResult
                {
                    Position = position, Kind = kind, RoadId = roadId, RoadDirection = roadDirection,
                };
            }
        }
    }
}
