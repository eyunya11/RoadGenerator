using System;
using System.Collections.Generic;

namespace RoadGenerator.Core
{
    /// <summary>
    /// 道路の点（両端と角）と、点どうしを結ぶ直線。
    /// 中心線に沿った距離と、折れ線に沿った長さを行き来する。直線の部分では、どちらでも同じ位置になる。
    /// </summary>
    internal sealed class RoadLegs
    {
        private readonly List<Vec2> _points = new List<Vec2>();
        private readonly List<double> _starts = new List<double>();
        private readonly List<double> _before = new List<double>();
        private readonly List<double> _after = new List<double>();

        // 中心線に沿った距離と、折れ線に沿った長さの組。間は比例で求める。
        private readonly List<double> _distances = new List<double>();
        private readonly List<double> _lines = new List<double>();

        public RoadLegs(RoadShape shape, bool isReversed)
        {
            PlanCurve plan = shape.Plan;
            AddPoint(plan.PointAt(0).Position, 0, 0, 0, 0, 0);
            foreach (SolvedCorner corner in plan.Corners)
            {
                AddPoint(
                    corner.Position, corner.StartDistance, corner.MiddleDistance, corner.EndDistance,
                    corner.StartLength, corner.EndLength);
            }

            AddPoint(plan.PointAt(plan.Length).Position, plan.Length, plan.Length, plan.Length, 0, 0);
            if (isReversed)
            {
                Reverse(plan.Length);
            }
        }

        /// <summary>点の数。</summary>
        public int Count => _points.Count;

        public Vec2 PointAt(int index) => _points[index];

        /// <summary>折れ線に沿った、始点から点までの長さ。</summary>
        public double StartOf(int index) => _starts[index];

        /// <summary>点の手前で、カーブになっている長さ。</summary>
        public double CurveBefore(int index) => _before[index];

        /// <summary>点の先で、カーブになっている長さ。</summary>
        public double CurveAfter(int index) => _after[index];

        /// <summary>折れ線に沿った長さが入る直線の番号。点の上では、手前の直線。</summary>
        public int LegAt(double line)
        {
            int leg = 0;
            while (leg + 2 < Count && line > _starts[leg + 1])
            {
                leg++;
            }

            return leg;
        }

        public double ToLine(double distance) => Interpolate(_distances, _lines, distance);

        public double ToDistance(double line) => Interpolate(_lines, _distances, line);

        private static double Interpolate(List<double> from, List<double> to, double value)
        {
            int i = 1;
            while (i + 1 < from.Count && value > from[i])
            {
                i++;
            }

            double size = from[i] - from[i - 1];
            double part = size > 0 ? Math.Max(0, Math.Min(1, (value - from[i - 1]) / size)) : 0;
            return to[i - 1] + (to[i] - to[i - 1]) * part;
        }

        private void AddPoint(Vec2 point, double start, double middle, double end, double before, double after)
        {
            double line = Count == 0 ? 0 : _starts[Count - 1] + (point - _points[Count - 1]).Length;
            _points.Add(point);
            _starts.Add(line);
            _before.Add(before);
            _after.Add(after);
            AddPair(start, line - before);
            AddPair(middle, line);
            AddPair(end, line + after);
        }

        private void AddPair(double distance, double line)
        {
            _distances.Add(distance);
            _lines.Add(line);
        }

        private void Reverse(double length)
        {
            double total = _starts[Count - 1];
            Flip(_starts, total);
            Flip(_lines, total);
            Flip(_distances, length);
            _points.Reverse();
            _before.Reverse();
            _after.Reverse();
            for (int i = 0; i < Count; i++)
            {
                (_before[i], _after[i]) = (_after[i], _before[i]);
            }
        }

        private static void Flip(List<double> values, double total)
        {
            values.Reverse();
            for (int i = 0; i < values.Count; i++)
            {
                values[i] = total - values[i];
            }
        }
    }
}
