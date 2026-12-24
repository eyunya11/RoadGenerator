using System;
using System.Collections.Generic;

namespace RoadGenerator.Core
{
    /// <summary>断面の面の並びに、外側の側面を足したもの。</summary>
    internal sealed class SectionProfile
    {
        private const double SideDepth = 0.3;
        private const double DepthBelowLowest = 0.05;
        private const double Tolerance = 1e-9;

        private readonly SectionStrip[] _strips;

        public SectionProfile(SectionLayout layout)
        {
            Layout = layout;

            IReadOnlyList<SectionStrip> top = layout.Strips;
            SectionStrip first = top[0];
            SectionStrip last = top[top.Count - 1];
            double lowest = first.LeftHeight;
            foreach (SectionStrip strip in top)
            {
                lowest = Math.Min(lowest, strip.RightHeight);
            }

            LeftBottom = Math.Min(first.LeftHeight - SideDepth, lowest - DepthBelowLowest);
            RightBottom = Math.Min(last.RightHeight - SideDepth, lowest - DepthBelowLowest);

            _strips = new SectionStrip[top.Count + 2];
            _strips[0] = new SectionStrip(
                SurfaceKind.Side, false, first.LeftOffset, LeftBottom, first.LeftOffset, first.LeftHeight);
            for (int i = 0; i < top.Count; i++)
            {
                _strips[i + 1] = top[i];
            }

            _strips[_strips.Length - 1] = new SectionStrip(
                SurfaceKind.Side, false, last.RightOffset, last.RightHeight, last.RightOffset, RightBottom);
        }

        public SectionLayout Layout { get; }

        public IReadOnlyList<SectionStrip> Strips => _strips;

        public double LeftBottom { get; }

        public double RightBottom { get; }

        /// <summary>点の並びが同じか。同じなら、すき間なくつながる。</summary>
        public bool Matches(SectionProfile other)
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
