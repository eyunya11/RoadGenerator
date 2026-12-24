using System;
using System.Collections.Generic;

namespace RoadGenerator.Core
{
    /// <summary>道路の片側の、縁石を下げる区間。</summary>
    internal sealed class KerbDrops
    {
        private const double RampLength = 1;

        private readonly List<(double Start, double End)> _drops = new List<(double Start, double End)>();
        private readonly double _length;

        /// <param name="ranges">縁石をなくす範囲。道路の長さに収めてあること。</param>
        public KerbDrops(IEnumerable<(double Start, double End)> ranges, double length)
        {
            _length = length;

            var sorted = new List<(double Start, double End)>(ranges);
            sorted.Sort();
            foreach ((double start, double end) in sorted)
            {
                int last = _drops.Count - 1;
                if (last >= 0 && start <= _drops[last].End)
                {
                    _drops[last] = (_drops[last].Start, Math.Max(_drops[last].End, end));
                }
                else
                {
                    _drops.Add((start, end));
                }
            }
        }

        /// <summary>下がり方が変わる距離。</summary>
        public IEnumerable<double> Breaks()
        {
            foreach ((double start, double end) in _drops)
            {
                yield return start;
                yield return end;
                double ramp = start > 0 && end < _length ? Math.Min(RampLength, (end - start) / 2) : RampLength;
                if (start > 0 && start + ramp < end)
                {
                    yield return start + ramp;
                }

                if (end < _length && end - ramp > start)
                {
                    yield return end - ramp;
                }
            }
        }

        /// <summary>縁石を下げる割合。0で元の高さ、1で車道と同じ高さ。</summary>
        public double At(double distance)
        {
            foreach ((double start, double end) in _drops)
            {
                if (distance >= start && distance <= end)
                {
                    // 道路の端は、縁石をなくす境目ではないので、下げたままにする。
                    double fromStart = start > 0 ? (distance - start) / RampLength : 1;
                    double fromEnd = end < _length ? (end - distance) / RampLength : 1;
                    return Math.Min(1, Math.Min(fromStart, fromEnd));
                }
            }

            return 0;
        }
    }
}
