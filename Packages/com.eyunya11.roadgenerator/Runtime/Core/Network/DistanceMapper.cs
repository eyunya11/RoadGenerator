using System.Collections.Generic;

namespace RoadGenerator.Core
{
    /// <summary>道路に沿った距離を、道路の形が変わったあとの同じ場所の距離に直す。</summary>
    internal sealed class DistanceMapper
    {
        private const double AtEnd = 1e-6;

        private readonly RoadShape _before;
        private readonly RoadShape _after;
        private readonly bool _isReversed;
        private readonly bool _keepsStart;
        private readonly bool _keepsEnd;

        /// <param name="isReversed">道路の向きが逆になったか。</param>
        /// <param name="keepsStart">元の始点が、いまも道路の端か。</param>
        /// <param name="keepsEnd">元の終点が、いまも道路の端か。</param>
        public DistanceMapper(
            RoadShape before, RoadShape after, bool isReversed = false, bool keepsStart = true, bool keepsEnd = true)
        {
            _before = before;
            _after = after;
            _isReversed = isReversed;
            _keepsStart = keepsStart;
            _keepsEnd = keepsEnd;
        }

        public RoadRange Map(RoadRange range)
        {
            RoadRange mapped = range.Clone();
            if (_isReversed && range.Side != RoadSide.Both)
            {
                mapped.Side = range.Side == RoadSide.Left ? RoadSide.Right : RoadSide.Left;
            }

            if (range.Start < range.End)
            {
                mapped.Start = Map(_isReversed ? range.End : range.Start);
                mapped.End = Map(_isReversed ? range.Start : range.End);
            }

            return mapped;
        }

        /// <summary>道路の端からの長さが変わらないとしたときの、新しい距離。残った端ごとに1つ返す。</summary>
        public IReadOnlyList<double> Expect(double distance)
        {
            var expected = new List<double>();
            if (_keepsStart)
            {
                expected.Add(_isReversed ? _after.Length - distance : distance);
            }

            if (_keepsEnd)
            {
                double fromEnd = _before.Length - distance;
                expected.Add(_isReversed ? fromEnd : _after.Length - fromEnd);
            }

            return expected;
        }

        private double Map(double distance)
        {
            // 道路の端まで届いていた範囲は、端が動いても端まで届かせる。
            if (_keepsStart && distance <= AtEnd)
            {
                return _isReversed ? _after.Length - distance : distance;
            }

            if (_keepsEnd && distance >= _before.Length - AtEnd)
            {
                double beyond = distance - _before.Length;
                return _isReversed ? -beyond : _after.Length + beyond;
            }

            return RoadLocator.Find(_after, _before.PointAt(distance).Position, Expect(distance));
        }
    }
}
