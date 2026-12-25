using System;
using System.Collections.Generic;
using System.Linq;

namespace RoadGenerator.Core
{
    /// <summary>断面に塗られている線1本の、位置と塗り方。</summary>
    internal readonly struct PaintedLine
    {
        private const double Tolerance = 1e-9;

        private PaintedLine(double left, double right, SurfaceKind surface, bool isDashed, bool isEdge)
        {
            Left = left;
            Right = right;
            Surface = surface;
            IsDashed = isDashed;
            IsEdge = isEdge;
        }

        /// <summary>左の端の位置。</summary>
        public double Left { get; }

        /// <summary>右の端の位置。</summary>
        public double Right { get; }

        public SurfaceKind Surface { get; }

        public bool IsDashed { get; }

        /// <summary>車道のいちばん外の、外側線か。</summary>
        public bool IsEdge { get; }

        /// <summary>画質で消した線は入らない。左から順。</summary>
        public static IReadOnlyList<PaintedLine> On(SectionLayout layout)
        {
            var lines = new List<PaintedLine>();
            foreach (SectionLine line in layout.Lines)
            {
                // 勾配が変わる中央の線は、面が2つに分かれている。
                SectionStrip[] strips = layout.Strips.Where(strip =>
                    (strip.Surface == SurfaceKind.WhiteLine || strip.Surface == SurfaceKind.OrangeLine)
                    && strip.LeftOffset >= line.Offset - Tolerance && strip.RightOffset <= line.Offset + Tolerance).ToArray();
                if (strips.Length > 0)
                {
                    bool isEdge = line.Role == LineRole.Outer && layout.Lines.All(other =>
                        other.Offset * line.Offset <= 0 || Math.Abs(other.Offset) <= Math.Abs(line.Offset));
                    lines.Add(new PaintedLine(
                        strips[0].LeftOffset, strips[strips.Length - 1].RightOffset, strips[0].Surface,
                        strips[0].IsDashed, isEdge));
                }
            }

            return lines;
        }

        /// <summary>逆向きに進むときの左右にする。</summary>
        public PaintedLine Reversed() => new PaintedLine(-Right, -Left, Surface, IsDashed, IsEdge);
    }
}
