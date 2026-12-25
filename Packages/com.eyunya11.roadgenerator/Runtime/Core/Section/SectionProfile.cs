using System;
using System.Collections.Generic;
using System.Linq;

namespace RoadGenerator.Core
{
    /// <summary>断面の面の並びに、外側の側面を足したもの。</summary>
    internal sealed class SectionProfile : StripProfile
    {
        /// <summary>側面の、道路の端からの深さ。</summary>
        internal const double SideDepth = 0.3;

        private const double DepthBelowLowest = 0.05;

        public SectionProfile(SectionLayout layout)
            : this(layout, BottomFrom(layout, layout.Strips[0].LeftHeight),
                BottomFrom(layout, layout.Strips[layout.Strips.Count - 1].RightHeight))
        {
        }

        private SectionProfile(SectionLayout layout, double leftBottom, double rightBottom)
            : base(WithSides(layout.Strips, leftBottom, rightBottom), leftBottom, rightBottom)
        {
            Layout = layout;
        }

        public SectionLayout Layout { get; }

        private static double BottomFrom(SectionLayout layout, double edge)
        {
            double lowest = Math.Min(layout.Strips[0].LeftHeight, layout.Strips.Min(strip => strip.RightHeight));
            return Math.Min(edge - SideDepth, lowest - DepthBelowLowest);
        }

        private static IEnumerable<SectionStrip> WithSides(
            IReadOnlyList<SectionStrip> top, double leftBottom, double rightBottom)
        {
            SectionStrip first = top[0];
            SectionStrip last = top[top.Count - 1];
            return top
                .Prepend(new SectionStrip(
                    SurfaceKind.Side, false, first.LeftOffset, leftBottom, first.LeftOffset, first.LeftHeight))
                .Append(new SectionStrip(
                    SurfaceKind.Side, false, last.RightOffset, last.RightHeight, last.RightOffset, rightBottom));
        }
    }
}
