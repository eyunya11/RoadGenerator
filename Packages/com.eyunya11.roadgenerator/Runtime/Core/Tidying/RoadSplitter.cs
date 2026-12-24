using System;
using System.Collections.Generic;
using System.Linq;

namespace RoadGenerator.Core
{
    /// <summary>道路を途中で2つに分けたときの、それぞれの角、高さの点、場所ごとの変更を求める。形は、できるだけ変えない。</summary>
    internal sealed class RoadSplitter
    {
        private const double SamePoint = 0.01;
        private const double SameLength = 0.01;
        private const double AtEdge = 1e-6;
        private const int Passes = 3;

        private readonly Road _road;
        private readonly RoadShape _shape;
        private readonly double _distance;
        private readonly Vec3 _point;
        private readonly SectionLayout _layout;

        // 新しい角と、そこで保ちたい元のカーブ。
        private readonly List<(RoadCorner Corner, SolvedCorner Old)> _first = new List<(RoadCorner, SolvedCorner)>();
        private readonly List<(RoadCorner Corner, SolvedCorner Old)> _second = new List<(RoadCorner, SolvedCorner)>();

        private RoadSplitter(Road road, RoadShape shape, double distance, RoadType type)
        {
            _road = road;
            _shape = shape;
            _distance = distance;
            _point = shape.PointAt(distance).Position;
            _layout = SectionLayout.Build(StandardRoadTypes.OrMissing(type).SectionFor(RoadForm.Auto), false);
        }

        /// <param name="first">始点側。番号と種類は元の道路と同じ。端の番号は直していない。</param>
        /// <param name="second">終点側。</param>
        /// <returns>制御点で直したカーブの途中では、分けられないので false。</returns>
        public static bool TrySplit(
            Road road, RoadShape shape, double distance, RoadType type, out Road first, out Road second)
        {
            first = road.Clone();
            second = road.Clone();
            var splitter = new RoadSplitter(road, shape, distance, type);
            if (!splitter.SplitCorners())
            {
                return false;
            }

            Vec2 start = shape.Plan.PointAt(0).Position;
            Vec2 end = shape.Plan.PointAt(shape.Length).Position;
            PlanCurve firstPlan = splitter.KeepCurves(start, splitter._first, splitter._point.Plan);
            PlanCurve secondPlan = splitter.KeepCurves(splitter._point.Plan, splitter._second, end);

            List<(double Distance, double Height)> before = splitter.CutHeights(true);
            List<(double Distance, double Height)> after = splitter.CutHeights(false);
            (first.Corners, first.Heights) = PlaceHeights(splitter._first, firstPlan, before);
            (second.Corners, second.Heights) = PlaceHeights(splitter._second, secondPlan, after);
            first.Ranges = splitter.CutRanges(true);
            second.Ranges = splitter.CutRanges(false);
            return true;
        }

        private bool SplitCorners()
        {
            foreach (SolvedCorner solved in _shape.Plan.Corners)
            {
                RoadCorner corner = _road.Corners[solved.Index].Clone();
                bool isBend = solved.EndDistance > solved.StartDistance;
                if (!isBend && Math.Abs(_distance - solved.MiddleDistance) <= SamePoint)
                {
                    // 分けた端が、この角の代わりになる。
                    continue;
                }

                if (_distance <= solved.StartDistance + AtEdge)
                {
                    _second.Add((corner, solved));
                }
                else if (_distance >= solved.EndDistance - AtEdge)
                {
                    _first.Add((corner, solved));
                }
                else if (corner.Mode == CornerMode.Free && !solved.IsFolded)
                {
                    return false;
                }
                else
                {
                    CutArc(solved);
                }
            }

            return true;
        }

        /// <summary>円弧を、同じ半径の2つの円弧に分ける。新しい角は、分けた所での接線の上に置く。</summary>
        private void CutArc(SolvedCorner solved)
        {
            PlanPoint start = _shape.Plan.PointAt(solved.StartDistance);
            PlanPoint end = _shape.Plan.PointAt(solved.EndDistance);
            double before = Tangent(solved.Radius, _distance - solved.StartDistance);
            double after = Tangent(solved.Radius, solved.EndDistance - _distance);
            _first.Add((Arc(start.Position + start.Direction * before), null));
            _second.Add((Arc(end.Position - end.Direction * after), null));

            RoadCorner Arc(Vec2 position) => new RoadCorner
            {
                Position = new Vec3(position, 0), Mode = CornerMode.Fixed, Radius = solved.Radius,
            };
        }

        private static double Tangent(double radius, double length) => radius * Math.Tan(length / radius / 2);

        /// <summary>
        /// 分けると隣の角がなくなり、使える長さが増えて、カーブが広がることがある。広がった角は、元の大きさに固定する。
        /// </summary>
        private PlanCurve KeepCurves(Vec2 start, List<(RoadCorner Corner, SolvedCorner Old)> corners, Vec2 end)
        {
            RoadCorner[] all = corners.Select(item => item.Corner).ToArray();
            PlanCurve plan = Solve();
            for (int pass = 0; pass < Passes; pass++)
            {
                bool isChanged = false;
                foreach (SolvedCorner solved in plan.Corners)
                {
                    isChanged |= Keep(all[solved.Index], corners[solved.Index].Old, solved);
                }

                if (!isChanged)
                {
                    break;
                }

                plan = Solve();
            }

            return plan;

            PlanCurve Solve() => PlanSolver.Solve(start, all, end, _layout.LeftWidth, _layout.RightWidth);
        }

        /// <returns>直したか。</returns>
        private static bool Keep(RoadCorner corner, SolvedCorner old, SolvedCorner solved)
        {
            bool isSame = old == null || old.IsFolded || double.IsInfinity(old.Radius)
                || (Math.Abs(old.StartLength - solved.StartLength) <= SameLength
                    && Math.Abs(old.EndLength - solved.EndLength) <= SameLength
                    && Math.Abs(old.Radius - solved.Radius) <= SameLength);
            if (isSame)
            {
                return false;
            }

            if (corner.Mode == CornerMode.Free)
            {
                corner.StartLength = old.StartLength;
                corner.StartHandle = old.StartHandle;
                corner.EndHandle = old.EndHandle;
                corner.EndLength = old.EndLength;
            }
            else
            {
                corner.Mode = CornerMode.Fixed;
                corner.Radius = old.Radius;
            }

            return true;
        }

        /// <summary>坂の折れ点を分ける。丸みの途中で切れるときは、切れた丸みごとに、切れ目の勾配に合う折れ点を置く。</summary>
        /// <returns>両端を含む折れ線。距離は、分けたあとの始点から測る。</returns>
        private List<(double Distance, double Height)> CutHeights(bool isFirst)
        {
            HeightProfile profile = _shape.Heights;
            var points = new List<(double Distance, double Height)>();
            for (int i = 0; i < profile.Points.Count; i++)
            {
                (double distance, double height, double half) = profile.Points[i];
                if (Math.Abs(distance - _distance) < half)
                {
                    double middle = isFirst ? (distance - half + _distance) / 2 : (_distance + distance + half) / 2;
                    points.Add((middle, _point.Y + profile.GradeAt(_distance) * (middle - _distance)));
                }
                else if (isFirst ? distance < _distance - SamePoint : distance > _distance + SamePoint)
                {
                    points.Add((distance, height));
                }
            }

            points.Insert(isFirst ? points.Count : 0, (_distance, _point.Y));
            return isFirst ? points : points.Select(point => (point.Distance - _distance, point.Height)).ToList();
        }

        /// <summary>角の高さを折れ線に合わせ、角のない折れ点を、高さの点にする。</summary>
        private static (List<RoadCorner> Corners, List<RoadHeight> Heights) PlaceHeights(
            List<(RoadCorner Corner, SolvedCorner Old)> corners, PlanCurve plan,
            List<(double Distance, double Height)> points)
        {
            var line = new HeightLine(points);
            foreach (SolvedCorner solved in plan.Corners)
            {
                RoadCorner corner = corners[solved.Index].Corner;
                corner.Position = new Vec3(corner.Position.Plan, line.At(solved.MiddleDistance));
            }

            List<RoadHeight> heights = points.Skip(1).Take(points.Count - 2)
                .Where(point => plan.Corners.All(
                    corner => Math.Abs(corner.MiddleDistance - point.Distance) > SamePoint))
                .Select(point => new RoadHeight { Distance = point.Distance, Height = point.Height }).ToList();
            return (corners.Select(item => item.Corner).ToList(), heights);
        }

        private List<RoadRange> CutRanges(bool isFirst)
        {
            var ranges = new List<RoadRange>();
            foreach (RoadRange range in _road.Ranges.Where(r => isFirst ? r.Start < _distance : r.End > _distance))
            {
                RoadRange cut = range.Clone();
                if (isFirst)
                {
                    cut.End = Math.Min(range.End, _distance);
                }
                else
                {
                    cut.Start = Math.Max(0, range.Start - _distance);
                    cut.End = range.End - _distance;
                }

                ranges.Add(cut);
            }

            return ranges;
        }
    }
}
