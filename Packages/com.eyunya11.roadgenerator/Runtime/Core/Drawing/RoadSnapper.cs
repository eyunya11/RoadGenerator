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

        /// <summary>一筆で輪を閉じるために要る、もう置いた点の数。</summary>
        private const int PointsToClose = 3;
        private const double Tie = 1e-6;
        private static readonly double SameDirection = Math.Sin(0.5 * Math.PI / 180);
        private static readonly double SmallestCrossing = Math.Sin(10 * Math.PI / 180);

        private static readonly int[] NoRoads = Array.Empty<int>();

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

            // 引き始めは、置いた点がまだない。
            Vec2? last = query.Points.Count > 0 ? query.Points[query.Points.Count - 1].Plan : (Vec2?)null;
            Vec2? previous = query.Points.Count > 1 ? query.Points[query.Points.Count - 2].Plan : (Vec2?)null;
            var lines = new List<Line>();
            if (last != null)
            {
                Vec2? direction = previous != null ? (last.Value - previous.Value).Normalized() : query.StartDirection;
                AddLines(index, query, last.Value, direction, NoRoads, lines);
            }

            AddExtensions(index, query, aim.Plan, last, NoRoads, lines);
            KeepNear(lines, aim.Plan, reach);

            IEnumerable<RoadEnd> ends = EndsOf(index, NoRoads);
            if (query.Points.Count >= PointsToClose)
            {
                ends = ends.Append(new RoadEnd(query.Points[0], null, 0));
            }

            var best = new Choice(aim.Plan);
            FindOnRoads(index, query, reach, level, last, ends, NoRoads, lines, best);
            if (best.Result != null && isOnRoad)
            {
                // 道路の上を指しているのに、つながらない点や、橋の下の地面の点を選ばない。
                return best.Result;
            }

            FindOnLines(reach, height, lines, best);
            if (last != null && previous != null && query.IsOn(SnapKind.SameLength))
            {
                FindSameLength(reach, height, last.Value, previous.Value, lines, best);
            }

            return best.Result ?? new SnapResult { Position = new Vec3(RoundLength(last, aim.Plan), height) };
        }

        /// <summary>
        /// つかんで動かしている端や角の行き先を、隣の点からの案内線に合わせる。端だけは、ほかの道路にも吸い付く。
        /// 動かしている道路と、それに付いている道路は、相手にしない。
        /// 道路の途中に付いた端は、その道路に沿ってしか動かないので、どこにも吸い付かない。
        /// </summary>
        /// <param name="query"><see cref="SnapQuery.Ground"/> は、動かす前と同じ高さの面に当たった位置。</param>
        public static SnapResult SnapDragged(RoadIndex index, SnapQuery query, RoadGrip grip)
        {
            RoadNetwork network = index.Network;
            Road road = network.FindRoad(grip.RoadId);
            double height = query.Ground.Y + query.HeightOffset;
            bool isEnd = grip.Kind == GripKind.End;
            bool isAttached = isEnd && network.FindNode(grip.Point.NodeId)?.OnRoadId > 0;
            if (query.IsFree || road == null || isAttached)
            {
                return new SnapResult { Position = new Vec3(query.Ground.Plan, height) };
            }

            HashSet<int> moving = MovingRoads(network, grip);
            RoadHit hit = default;
            bool isOnRoad = isEnd && query.IsOn(SnapKind.RoadMiddle) && index.TryPick(query.Ray, moving, out hit);
            Vec3 aim = isOnRoad ? query.Ray.PointAt(hit.RayDistance) : query.Ground;
            double reach = query.ReachAt(query.Ray.DistanceTo(aim));

            var lines = new List<Line>();
            Vec2[] points = PointsOf(network, road);
            Vec2? last = null;
            foreach ((int at, int step) in NeighboursOf(road, grip))
            {
                Vec2 origin = points[at];
                last = isEnd ? origin : last;
                Vec2 toGrip = grip.Position.Plan - origin;
                if (query.IsOn(SnapKind.Original) && toGrip.Length > ShortestStep)
                {
                    lines.Add(new Line(origin, toGrip.Normalized(), SnapKind.Original, true));
                }

                bool hasNext = at + step >= 0 && at + step < points.Length;
                AddLines(
                    index, query, origin, hasNext ? (origin - points[at + step]).Normalized() : (Vec2?)null, moving, lines);
            }

            AddExtensions(index, query, aim.Plan, last, moving, lines);
            KeepNear(lines, aim.Plan, reach);

            var best = new Choice(aim.Plan);
            if (isEnd)
            {
                IEnumerable<RoadEnd> ends = EndsOf(index, moving);
                RoadNode opposite = network.FindNode(
                    road.StartNodeId == grip.Point.NodeId ? road.EndNodeId : road.StartNodeId);
                if (road.Corners.Count + 2 > PointsToClose && opposite.Id != grip.Point.NodeId)
                {
                    ends = ends.Append(new RoadEnd(opposite.Position, null, road.Id));
                }

                FindOnRoads(
                    index, query, reach, isOnRoad ? hit.Position.Y : (double?)null, last, ends, moving, lines, best);
                if (best.Result != null && isOnRoad)
                {
                    return best.Result;
                }
            }

            FindOnLines(reach, height, lines, best);
            return best.Result ?? new SnapResult { Position = new Vec3(RoundLength(last, aim.Plan), height) };
        }

        /// <summary>つかんだ所と一緒に形が変わる道路。</summary>
        private static HashSet<int> MovingRoads(RoadNetwork network, RoadGrip grip)
        {
            var moving = new HashSet<int> { grip.RoadId };
            if (grip.Kind == GripKind.End)
            {
                moving.UnionWith(network.Roads.Where(road => road.Uses(grip.Point.NodeId)).Select(road => road.Id));
            }

            int count;
            do
            {
                count = moving.Count;
                var nodes = new HashSet<int>(
                    network.Nodes.Where(node => moving.Contains(node.OnRoadId)).Select(node => node.Id));
                moving.UnionWith(network.Roads
                    .Where(road => nodes.Contains(road.StartNodeId) || nodes.Contains(road.EndNodeId))
                    .Select(road => road.Id));
            }
            while (moving.Count > count);

            return moving;
        }

        /// <summary>始点、角、終点を順に並べたもの。</summary>
        private static Vec2[] PointsOf(RoadNetwork network, Road road) =>
            road.Corners.Select(corner => corner.Position.Plan)
                .Prepend(network.FindNode(road.StartNodeId).Position.Plan)
                .Append(network.FindNode(road.EndNodeId).Position.Plan).ToArray();

        /// <summary>つかんだ所の隣の点の番号と、そこからさらに隣へ進む向き。番号は、始点を0として数える。</summary>
        private static (int At, int Step)[] NeighboursOf(Road road, RoadGrip grip)
        {
            int last = road.Corners.Count + 1;
            switch (grip.Kind)
            {
                case GripKind.End:
                    return new[] { road.StartNodeId == grip.Point.NodeId ? (1, 1) : (last - 1, -1) };
                case GripKind.Line:
                    return new[] { (grip.CornerIndex, -1), (grip.CornerIndex + 1, 1) };
                default:
                    return new[] { (grip.CornerIndex, -1), (grip.CornerIndex + 2, 1) };
            }
        }

        /// <summary>点から出る案内線を足す。同じ所から同じ向きに出る線は、先のものだけにする。</summary>
        /// <param name="direction">点までの区間の向き。</param>
        private static void AddLines(
            RoadIndex index, SnapQuery query, Vec2 origin, Vec2? direction, IReadOnlyCollection<int> ignored,
            List<Line> lines)
        {
            if (direction != null)
            {
                Add(direction.Value, SnapKind.Straight, true);
                Add(direction.Value.Left(), SnapKind.Square, false);
            }

            List<Vec2> roads = NearDirections(index, origin, ignored).ToList();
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
                bool isKnown = lines.Any(other => (other.Origin - origin).Length <= SamePoint
                    && Math.Abs(Vec2.Cross(other.Direction, line)) < SameDirection);
                if (query.IsOn(kind) && !isKnown)
                {
                    lines.Add(new Line(origin, line, kind, isRay));
                }
            }
        }

        /// <summary>近くの道路を、端からまっすぐ延ばした線を足す。</summary>
        private static void AddExtensions(
            RoadIndex index, SnapQuery query, Vec2 aim, Vec2? last, IReadOnlyCollection<int> ignored, List<Line> lines)
        {
            if (!query.IsOn(SnapKind.Extension))
            {
                return;
            }

            lines.AddRange(
                from id in index.Near(aim, ExtensionReach)
                where !ignored.Contains(id)
                from end in Ends(id, index.Shape(id))
                where (end.Position.Plan - aim).Length <= ExtensionReach
                    && (last == null || (end.Position.Plan - last.Value).Length > SamePoint)
                select new Line(end.Position.Plan, end.Direction.Value, SnapKind.Extension, true));
        }

        private static void KeepNear(List<Line> lines, Vec2 aim, double reach) =>
            lines.RemoveAll(line => line.GapTo(aim) > reach * PointReach || !line.IsAhead(aim));

        private static IEnumerable<Vec2> NearDirections(
            RoadIndex index, Vec2 position, IReadOnlyCollection<int> ignored) => (
            from id in index.Near(position, ParallelReach)
            where !ignored.Contains(id)
            let shape = index.Shape(id)
            let nearest = shape.Plan.Nearest(position)
            where nearest.Gap <= ParallelReach
            orderby nearest.Gap, id
            select shape.Plan.PointAt(nearest.Distance).Direction).Take(ParallelCount);

        private static IEnumerable<RoadEnd> EndsOf(RoadIndex index, IReadOnlyCollection<int> ignored) =>
            from id in index.Network.Roads.Select(road => road.Id).Distinct()
            where !ignored.Contains(id)
            let shape = index.Shape(id)
            where shape != null
            from end in Ends(id, shape)
            select end;

        private static RoadEnd[] Ends(int roadId, RoadShape shape)
        {
            RoadPoint start = shape.PointAt(0);
            RoadPoint end = shape.PointAt(shape.Length);
            return new[]
            {
                new RoadEnd(start.Position, start.Direction * -1, roadId),
                new RoadEnd(end.Position, end.Direction, roadId),
            };
        }

        /// <summary>道路の端と、道路の途中から選ぶ。</summary>
        private static void FindOnRoads(
            RoadIndex index, SnapQuery query, double reach, double? level, Vec2? last, IEnumerable<RoadEnd> ends,
            IReadOnlyCollection<int> ignored, List<Line> lines, Choice best)
        {
            if (query.IsOn(SnapKind.RoadEnd))
            {
                FindEnds(ends, query, level, best);
            }

            if (query.IsOn(SnapKind.RoadMiddle))
            {
                FindRoads(index, query, reach, level, last, ignored, lines, best);
            }
        }

        // 高架の端は、地面に当たった位置から離れて見えるので、光線との離れで比べる。
        /// <param name="level">マウスが載っている道路の高さ。載っていなければ null。</param>
        private static void FindEnds(IEnumerable<RoadEnd> ends, SnapQuery query, double? level, Choice best)
        {
            double bestGap = double.PositiveInfinity;
            double bestDepth = double.PositiveInfinity;
            foreach (RoadEnd end in ends)
            {
                double gap = query.Ray.GapTo(end.Position);
                double depth = query.Ray.DistanceTo(end.Position);
                bool isHidden = level != null && end.Position.Y < level.Value - SameLevel;
                if (isHidden || gap > query.ReachAt(depth) * PointReach)
                {
                    continue;
                }

                if (gap < bestGap - Tie || (gap <= bestGap + Tie && depth < bestDepth - Tie))
                {
                    bestGap = gap;
                    bestDepth = depth;
                    best.Take(Rank.End, gap, end.Position, SnapKind.RoadEnd, end.RoadId, end.Direction);
                }
            }
        }

        /// <param name="level">マウスが載っている道路の高さ。載っていなければ null。</param>
        private static void FindRoads(
            RoadIndex index, SnapQuery query, double reach, double? level, Vec2? last,
            IReadOnlyCollection<int> ignored, List<Line> lines, Choice best)
        {
            double pointReach = reach * PointReach;
            foreach (int id in index.Near(best.Aim, Math.Max(ParallelReach, pointReach))
                .Where(id => !ignored.Contains(id)).ToArray())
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

        /// <summary>案内線どうしの交点と、案内線の上で、線の始まりから1 m刻みの所から選ぶ。</summary>
        private static void FindOnLines(double reach, double height, List<Line> lines, Choice best)
        {
            FindCrossings(reach, height, lines, best);
            foreach (Line line in lines)
            {
                double along = Math.Round(Vec2.Dot(best.Aim - line.Origin, line.Direction));
                best.Offer(Rank.Line, reach + LineReachExtra, line.PointAt(along), height, line.Kind, line);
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

        /// <summary>道路の端。</summary>
        private readonly struct RoadEnd
        {
            public RoadEnd(Vec3 position, Vec2? direction, int roadId)
            {
                Position = position;
                Direction = direction;
                RoadId = roadId;
            }

            public Vec3 Position { get; }

            /// <summary>道路の外へ向かう向き。引いている途中の線と、動かしている道路では null。</summary>
            public Vec2? Direction { get; }

            /// <summary>引いている途中の線では0。</summary>
            public int RoadId { get; }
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
