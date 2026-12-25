using System;
using System.Collections.Generic;

namespace RoadGenerator.Core
{
    /// <summary>上から見て、点を囲む長方形。</summary>
    internal readonly struct PlanBox
    {
        private readonly double _left;
        private readonly double _right;
        private readonly double _bottom;
        private readonly double _top;

        public PlanBox(Vec2 a, Vec2 b, Vec2 c)
        {
            _left = Math.Min(a.X, Math.Min(b.X, c.X));
            _right = Math.Max(a.X, Math.Max(b.X, c.X));
            _bottom = Math.Min(a.Z, Math.Min(b.Z, c.Z));
            _top = Math.Max(a.Z, Math.Max(b.Z, c.Z));
        }

        public PlanBox(IEnumerable<Vec2> points)
        {
            _left = _bottom = double.PositiveInfinity;
            _right = _top = double.NegativeInfinity;
            foreach (Vec2 point in points)
            {
                _left = Math.Min(_left, point.X);
                _right = Math.Max(_right, point.X);
                _bottom = Math.Min(_bottom, point.Z);
                _top = Math.Max(_top, point.Z);
            }
        }

        public bool Overlaps(PlanBox other) =>
            _left <= other._right && other._left <= _right && _bottom <= other._top && other._bottom <= _top;
    }
}
