using System;
using System.Collections.Generic;
using System.Linq;

namespace RoadGenerator.Core
{
    /// <summary>道路の断面の線を、交差点の中へ延ばす道すじ。左右は、進む向きから見る。</summary>
    internal sealed class LinePath
    {
        /// <summary>切れ目でこれより短くなった破線は引かない（m）。</summary>
        internal const double ShortestDash = 1;

        private const double Tolerance = 1e-6;
        private const double DashLength = RoadMeshChunkBuilder.DashLength;

        private readonly List<Cell> _cells = new List<Cell>();
        private readonly List<Phase> _phases = new List<Phase>();
        private readonly List<(double Start, double End)> _breaks = new List<(double Start, double End)>();
        private double _length;

        /// <summary>道すじの長さ。</summary>
        public double Length => _length;

        /// <summary>道路に沿って進む。</summary>
        public void AddRoad(JunctionStretch stretch, double from, double to)
        {
            int sign = to >= from ? 1 : -1;
            double begin = _length;
            double low = Math.Min(from, to);
            double high = Math.Max(from, to);
            foreach (int i in Enumerable.Range(0, stretch.Count - 1))
            {
                double start = stretch.DistanceAt(i);
                double end = stretch.DistanceAt(i + 1);
                double cellLow = Math.Max(low, start);
                double cellHigh = Math.Min(high, end);
                if (cellHigh - cellLow <= Tolerance)
                {
                    continue;
                }

                RoadFrame before = stretch.FrameAt(i);
                RoadFrame after = stretch.FrameAt(i + 1);
                _cells.Add(new Cell(
                    begin + Math.Abs((sign > 0 ? cellLow : cellHigh) - from),
                    begin + Math.Abs((sign > 0 ? cellHigh : cellLow) - from),
                    offset => PointAt(sign > 0 ? cellLow : cellHigh, offset * sign),
                    offset => PointAt(sign > 0 ? cellHigh : cellLow, offset * sign),
                    LinesAt(stretch, (cellLow + cellHigh) / 2, sign)));

                Vec2 PointAt(double distance, double offset) => Mix(
                    before.At(offset, 0).Plan, after.At(offset, 0).Plan, (distance - start) / (end - start));
            }

            _phases.Add(new Phase(begin, begin + high - low, from, sign));
            _length = begin + high - low;
        }

        /// <summary>前の道路の線のまま、2つの道路の間の曲線に沿って進む。</summary>
        /// <param name="rows">車道の左右の縁。</param>
        /// <param name="distance">曲線に入る所の、前の道路に沿った距離。</param>
        public void AddCurve(
            IReadOnlyList<(Vec2 Left, Vec2 Right)> rows, JunctionStretch stretch, double distance, int sign)
        {
            double begin = _length;
            double half = (rows[0].Left - rows[0].Right).Length / 2;
            IReadOnlyList<PaintedLine> lines = LinesAt(stretch, distance - sign * Tolerance, sign);
            for (int i = 1; i < rows.Count; i++)
            {
                (Vec2 Left, Vec2 Right) before = rows[i - 1];
                (Vec2 Left, Vec2 Right) after = rows[i];
                double length = ((after.Left + after.Right) - (before.Left + before.Right)).Length / 2;
                _cells.Add(new Cell(
                    _length, _length + length, offset => PointOn(before, offset), offset => PointOn(after, offset), lines));
                _length += length;
            }

            _phases.Add(new Phase(begin, _length, distance, sign));

            Vec2 PointOn((Vec2 Left, Vec2 Right) row, double offset) => Mix(row.Right, row.Left, (offset / half + 1) / 2);
        }

        /// <summary>外側線のほかの線を、この範囲では引かない。</summary>
        public void AddBreak(double start, double end) => _breaks.Add((start, end));

        /// <param name="isDrawn">引く線を選ぶ。</param>
        /// <param name="continuesBefore">始まりの先に、同じ線が続いているか。</param>
        /// <param name="continuesAfter">終わりの先に、同じ線が続いているか。</param>
        public IEnumerable<RoadMark> Create(Func<PaintedLine, bool> isDrawn, bool continuesBefore, bool continuesAfter)
        {
            var whole = new List<(double Start, double End)> { (0, _length) };
            List<(double Start, double End)> dashes = FindDashes(continuesBefore, continuesAfter);
            foreach (Cell cell in _cells)
            {
                foreach (PaintedLine line in cell.Lines.Where(isDrawn))
                {
                    IEnumerable<(double Start, double End)> painted = line.IsDashed ? dashes : whole;
                    foreach ((double start, double end) in line.IsEdge ? painted : Subtract(painted, _breaks))
                    {
                        double from = (Math.Max(start, cell.Start) - cell.Start) / (cell.End - cell.Start);
                        double to = (Math.Min(end, cell.End) - cell.Start) / (cell.End - cell.Start);
                        if ((to - from) * (cell.End - cell.Start) > Tolerance)
                        {
                            yield return new RoadMark(
                                Mix(cell.From(line.Left), cell.To(line.Left), from),
                                Mix(cell.From(line.Right), cell.To(line.Right), from),
                                Mix(cell.From(line.Right), cell.To(line.Right), to),
                                Mix(cell.From(line.Left), cell.To(line.Left), to), line.Surface);
                        }
                    }
                }
            }
        }

        /// <summary>範囲から、切れ目を除く。</summary>
        internal static IEnumerable<(double Start, double End)> Subtract(
            IEnumerable<(double Start, double End)> ranges, IEnumerable<(double Start, double End)> breaks)
        {
            foreach ((double start, double end) in ranges)
            {
                double from = start;
                foreach ((double breakStart, double breakEnd) in breaks.OrderBy(item => item.Start))
                {
                    if (breakEnd > from && breakStart < end)
                    {
                        if (breakStart > from)
                        {
                            yield return (from, breakStart);
                        }

                        from = Math.Max(from, breakEnd);
                    }
                }

                if (from < end)
                {
                    yield return (from, end);
                }
            }
        }

        private static IReadOnlyList<PaintedLine> LinesAt(JunctionStretch stretch, double distance, int sign)
        {
            IReadOnlyList<PaintedLine> lines = stretch.LinesAt(distance);
            return sign > 0 ? lines : lines.Select(line => line.Reversed()).ToArray();
        }

        private static Vec2 Mix(Vec2 a, Vec2 b, double t) => a + (b - a) * t;

        /// <summary>破線を塗る範囲。道路に沿った並びのまま、短い切れ端を除く。</summary>
        private List<(double Start, double End)> FindDashes(bool continuesBefore, bool continuesAfter)
        {
            var dashes = new List<(double Start, double End)>();
            for (int i = 0; i < _phases.Count; i++)
            {
                Phase phase = _phases[i];
                double start = phase.Start - (i == 0 && continuesBefore ? DashLength : 0);
                double end = phase.End + (i == _phases.Count - 1 && continuesAfter ? DashLength : 0);
                double low = Math.Min(phase.DistanceAt(start), phase.DistanceAt(end));
                double high = Math.Max(phase.DistanceAt(start), phase.DistanceAt(end));
                for (double dash = Math.Floor(low / (2 * DashLength)) * 2 * DashLength; dash < high; dash += 2 * DashLength)
                {
                    double from = phase.PlaceOf(Math.Max(low, dash));
                    double to = phase.PlaceOf(Math.Min(high, dash + DashLength));
                    if (dash + DashLength > low)
                    {
                        dashes.Add((Math.Min(from, to), Math.Max(from, to)));
                    }
                }
            }

            var joined = new List<(double Start, double End)>();
            foreach ((double start, double end) in Subtract(dashes, _breaks).OrderBy(dash => dash.Start))
            {
                int last = joined.Count - 1;
                if (last >= 0 && start <= joined[last].End + Tolerance)
                {
                    joined[last] = (joined[last].Start, Math.Max(joined[last].End, end));
                }
                else
                {
                    joined.Add((start, end));
                }
            }

            return joined.FindAll(dash => dash.End - dash.Start >= ShortestDash - Tolerance);
        }

        /// <summary>線の並びが変わらない、まっすぐな1区間。</summary>
        private sealed class Cell
        {
            /// <param name="from">始まりで、左への位置から点を求める。</param>
            /// <param name="to">終わりで、左への位置から点を求める。</param>
            public Cell(
                double start, double end, Func<double, Vec2> from, Func<double, Vec2> to,
                IReadOnlyList<PaintedLine> lines)
            {
                Start = start;
                End = end;
                From = from;
                To = to;
                Lines = lines;
            }

            public double Start { get; }

            public double End { get; }

            public Func<double, Vec2> From { get; }

            public Func<double, Vec2> To { get; }

            public IReadOnlyList<PaintedLine> Lines { get; }
        }

        /// <summary>破線の並びを決める、道路に沿った距離との対応。</summary>
        private readonly struct Phase
        {
            private readonly double _distance;
            private readonly int _sign;

            public Phase(double start, double end, double distance, int sign)
            {
                Start = start;
                End = end;
                _distance = distance;
                _sign = sign;
            }

            public double Start { get; }

            public double End { get; }

            public double DistanceAt(double place) => _distance + _sign * (place - Start);

            public double PlaceOf(double distance) => Start + (distance - _distance) * _sign;
        }
    }
}
