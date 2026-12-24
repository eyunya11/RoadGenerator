using System;
using System.Collections.Generic;

namespace RoadGenerator.Core
{
    /// <summary>とがる角の前後で、内側の幅を狭める区間。角の反対側の道路と重なる所を、角の二等分線で切る。</summary>
    internal readonly struct WidthTaper
    {
        private const double JustInside = 1e-7;

        private readonly double _joint;
        private readonly double _direction;
        private readonly double _jointWidth;
        private readonly double _slope;
        private readonly double _overlap;

        /// <param name="joint">カーブと直線の境目。</param>
        /// <param name="direction">直線がのびる向き。始点側なら-1、終点側なら1。</param>
        /// <param name="jointWidth">境目での幅。</param>
        /// <param name="slope">幅が1 m広がるまでの長さ。</param>
        /// <param name="overlap">角の反対側の道路と重なる長さ。</param>
        /// <param name="reach">直線と、その先のカーブを合わせた長さ。すぐ先のカーブの外側も重なることがある。</param>
        private WidthTaper(
            bool isLeft, double joint, double direction, double jointWidth, double slope, double overlap, double reach)
        {
            IsLeft = isLeft;
            _joint = joint;
            _direction = direction;
            _jointWidth = jointWidth;
            _slope = slope;
            _overlap = Math.Min(overlap, reach);
        }

        public bool IsLeft { get; }

        public static IEnumerable<WidthTaper> Find(PlanCurve plan, double leftWidth, double rightWidth)
        {
            var curves = new List<SolvedCorner>();
            foreach (SolvedCorner corner in plan.Corners)
            {
                if (corner.EndDistance - corner.StartDistance > JustInside * 2)
                {
                    curves.Add(corner);
                }
            }

            for (int i = 0; i < curves.Count; i++)
            {
                SolvedCorner corner = curves[i];
                bool isLeft = corner.Turn > 0;
                double width = isLeft ? leftWidth : rightWidth;
                double before = corner.StartDistance - (i > 0 ? curves[i - 1].EndDistance : 0);
                double after = (i + 1 < curves.Count ? curves[i + 1].StartDistance : plan.Length) - corner.EndDistance;
                double reachBefore = before + Span(curves, i - 1);
                double reachAfter = after + Span(curves, i + 1);
                double slope = Math.Tan(Math.Min(Math.Abs(corner.Turn), PlanSolver.SharpestTurn) / 2);
                double startWidth = Radius(plan, corner, corner.StartDistance + JustInside);
                double endWidth = Radius(plan, corner, corner.EndDistance - JustInside);
                if (startWidth < width)
                {
                    yield return new WidthTaper(
                        isLeft, corner.StartDistance, -1, startWidth, slope, reachAfter, reachBefore);
                }

                if (endWidth < width)
                {
                    yield return new WidthTaper(
                        isLeft, corner.EndDistance, 1, endWidth, slope, reachBefore, reachAfter);
                }
            }
        }

        /// <summary>その場所で使える幅。</summary>
        public double LimitAt(double distance)
        {
            double along = (distance - _joint) * _direction;
            if (along < 0)
            {
                return double.PositiveInfinity;
            }

            // 重なりが終わったら、45度で元の幅に戻す。
            return _jointWidth + Math.Min(along, _overlap) / _slope + Math.Max(0, along - _overlap);
        }

        /// <summary>幅の変わり方が変わる距離。</summary>
        public IEnumerable<double> Breaks(double fullWidth)
        {
            double full = (fullWidth - _jointWidth) * _slope;
            if (full > _overlap)
            {
                yield return _joint + _direction * _overlap;
                full = _overlap + fullWidth - _jointWidth - _overlap / _slope;
            }

            yield return _joint + _direction * full;
        }

        /// <summary>隣のカーブの長さ。隣がなければ0。</summary>
        private static double Span(List<SolvedCorner> curves, int index) =>
            index >= 0 && index < curves.Count ? curves[index].EndDistance - curves[index].StartDistance : 0;

        private static double Radius(PlanCurve plan, SolvedCorner corner, double distance)
        {
            double curvature = plan.PointAt(distance).Curvature * Math.Sign(corner.Turn);
            return curvature > 0 ? 1 / curvature : double.PositiveInfinity;
        }
    }
}
