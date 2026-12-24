using System;
using System.Collections.Generic;
using System.Linq;

namespace RoadGenerator.Core
{
    /// <summary>種類、場所ごとの変更、画質から、道路のそれぞれの場所で使う断面を決める。</summary>
    internal sealed class SectionPlan
    {
        private readonly MeshQuality _quality;
        private readonly RoadRange[] _ranges;
        private readonly List<SectionPiece> _pieces = new List<SectionPiece>();

        public SectionPlan(RoadType type, IReadOnlyList<RoadRange> ranges, MeshQuality quality, double length)
        {
            _quality = quality;
            _ranges = ranges.Select(range => Clip(range, length)).Where(range => range.Start < range.End).ToArray();
            KerbDrops left = FindDrops(RoadSide.Left, length);
            KerbDrops right = FindDrops(RoadSide.Right, length);

            var breaks = new List<double> { 0, length };
            breaks.AddRange(_ranges.SelectMany(range => new[] { range.Start, range.End }));
            breaks.AddRange(left.Breaks());
            breaks.AddRange(right.Breaks());
            breaks.Sort();

            double start = 0;
            foreach (double end in breaks)
            {
                if (end - start > RoadSampler.SameDistance)
                {
                    double middle = (start + end) / 2;
                    _pieces.Add(new SectionPiece(
                        start, end, type.SectionFor(FormAt(middle)), CreateOptions(middle), left, right));
                    start = end;
                }
            }
        }

        public double LeftWidth => _pieces.Max(piece => piece.Middle.Layout.LeftWidth);

        public double RightWidth => _pieces.Max(piece => piece.Middle.Layout.RightWidth);

        public bool HasDashes => _pieces.Any(piece => piece.Middle.Strips.Any(strip => strip.IsDashed));

        /// <summary>断面の決め方が変わる距離。</summary>
        public IEnumerable<double> Breaks => _pieces.Select(piece => piece.End);

        public SectionPiece PieceAt(double distance) =>
            _pieces.FirstOrDefault(piece => distance < piece.End) ?? _pieces[_pieces.Count - 1];

        public RoadForm FormAt(double distance) => Last(RangeKind.Form, distance)?.Form ?? RoadForm.Auto;

        /// <summary>場所ごとの変更で、物を置くと決めているか。</summary>
        /// <returns>変更がなければ null。</returns>
        public bool? ObjectsAt(RoadObjectKind kind, double distance, RoadSide side) =>
            _ranges.LastOrDefault(range =>
                range.Kind == RangeKind.Objects && range.Object == kind && Holds(range, distance)
                && Covers(range, side))?.IsOn;

        private static RoadRange Clip(RoadRange range, double length)
        {
            RoadRange clipped = range.Clone();
            clipped.Start = Math.Max(0, range.Start);
            clipped.End = Math.Min(length, range.End);
            return clipped;
        }

        private static bool Covers(RoadRange range, RoadSide side) => range.Side == RoadSide.Both || range.Side == side;

        private static bool Holds(RoadRange range, double distance) =>
            range.Start <= distance && distance < range.End;

        private KerbDrops FindDrops(RoadSide side, double length) => new KerbDrops(
            _ranges.Where(range => range.Kind == RangeKind.NoKerb && Covers(range, side))
                .Select(range => (range.Start, range.End)),
            length);

        /// <summary>その場所に当てはまる範囲のうち、いちばん後ろのもの。</summary>
        private RoadRange Last(RangeKind kind, double distance, RoadSide side = RoadSide.Both) =>
            _ranges.LastOrDefault(range =>
                range.Kind == kind && Holds(range, distance)
                && (side == RoadSide.Both || Covers(range, side)));

        private SectionOptions CreateOptions(double distance) => new SectionOptions
        {
            Crown = _quality.Crown,
            KerbShape = _quality.KerbShape,
            Lines = _quality.Lines,
            DashedLines = _quality.DashedLines,
            Left = CreateSide(distance, RoadSide.Left),
            Right = CreateSide(distance, RoadSide.Right),
            CenterLine = ChooseLine(Last(RangeKind.CenterLine, distance)),
            LaneLine = ChooseLine(Last(RangeKind.LaneLine, distance)),
        };

        private SideOptions CreateSide(double distance, RoadSide side) => new SideOptions
        {
            HasSidewalk = Last(RangeKind.NoSidewalk, distance, side) == null,
            OuterLine = ChooseLine(Last(RangeKind.OuterLine, distance, side)),
        };

        private static LineChoice? ChooseLine(RoadRange range) =>
            range == null ? (LineChoice?)null : new LineChoice(range.Style, range.Color);
    }
}
