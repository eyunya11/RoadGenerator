using System;
using System.Collections.Generic;
using System.Linq;

namespace RoadGenerator.Core
{
    /// <summary>左から右へ並ぶ面。隣の断面の同じ番号の面との間に、面を張る。</summary>
    internal class StripProfile
    {
        private const double Tolerance = 1e-9;

        private readonly SectionStrip[] _strips;

        /// <param name="leftBottom">切り口をふさぐとき、左の端で面を止める高さ。</param>
        public StripProfile(IEnumerable<SectionStrip> strips, double leftBottom, double rightBottom)
        {
            _strips = strips.ToArray();
            LeftBottom = leftBottom;
            RightBottom = rightBottom;
        }

        public IReadOnlyList<SectionStrip> Strips => _strips;

        public double LeftBottom { get; }

        public double RightBottom { get; }

        public double LeftOffset => _strips[0].LeftOffset;

        public double RightOffset => _strips[_strips.Length - 1].RightOffset;

        /// <summary>左の端を、指定した位置で止めた断面。</summary>
        public StripProfile Narrow(double limit) => limit >= LeftOffset ? this : new StripProfile(
            _strips.Select(strip => new SectionStrip(
                strip.Surface, strip.IsDashed, Math.Min(strip.LeftOffset, limit), strip.LeftHeight,
                Math.Min(strip.RightOffset, limit), strip.RightHeight)),
            LeftBottom, RightBottom);

        /// <summary>点の並びが同じか。同じなら、すき間なくつながる。</summary>
        public bool Matches(StripProfile other)
        {
            if (ReferenceEquals(this, other))
            {
                return true;
            }

            if (_strips.Length != other._strips.Length)
            {
                return false;
            }

            for (int i = 0; i < _strips.Length; i++)
            {
                SectionStrip a = _strips[i];
                SectionStrip b = other._strips[i];
                if (Math.Abs(a.LeftOffset - b.LeftOffset) > Tolerance
                    || Math.Abs(a.LeftHeight - b.LeftHeight) > Tolerance
                    || Math.Abs(a.RightOffset - b.RightOffset) > Tolerance
                    || Math.Abs(a.RightHeight - b.RightHeight) > Tolerance)
                {
                    return false;
                }
            }

            return true;
        }
    }
}
