using System;
using System.Collections.Generic;
using System.Linq;

namespace RoadGenerator.Core
{
    /// <summary>断面を、位置と高さの決まった面の並びに直したもの。位置0は、車道の中央。</summary>
    public sealed class SectionLayout
    {
        private const double CrownSlope = 0.02;
        private const double LineWidth = 0.15;
        private const double CenterLineRoadWidth = 5.5;
        private const int LaneLineCount = 4;
        private const double Tolerance = 1e-9;

        private readonly RoadSection _section;
        private readonly SectionOptions _options;
        private readonly List<SectionStrip> _strips = new List<SectionStrip>();
        private readonly List<SectionLine> _lines = new List<SectionLine>();
        private readonly double _laneWidth;
        private readonly int _laneCount;
        private readonly double _crownCenter;
        private readonly double _crownFlat;
        private double _offset;
        private double _height;

        private SectionLayout(RoadSection section, SectionOptions options)
        {
            _section = section;
            _options = options;

            List<SectionBand> bands = section.Bands;
            int first = bands.FindIndex(IsCarriageway);
            int last = bands.FindLastIndex(IsCarriageway);
            double half = bands.Skip(first).Take(last - first + 1).Sum(band => band.Width) / 2;
            _laneWidth = bands.Where(band => band.Kind == BandKind.Lane).Sum(band => band.Width);
            _laneCount = bands.Count(band => band.Kind == BandKind.Lane);

            int from = options.Left.HasSidewalk ? 0 : FirstKept(bands, first);
            int to = options.Right.HasSidewalk ? bands.Count - 1 : LastKept(bands, last);

            // 位置は、それぞれの側の車道の端から外へ数える。片側を変えても、もう片側がずれない。
            var edges = new double[bands.Count + 1];
            edges[first] = half;
            for (int i = first - 1; i >= 0; i--)
            {
                edges[i] = edges[i + 1] + bands[i].Width;
            }

            for (int i = first; i < last; i++)
            {
                edges[i + 1] = edges[i] - bands[i].Width;
            }

            edges[last + 1] = -half;
            for (int i = last + 1; i < bands.Count; i++)
            {
                edges[i + 1] = edges[i] - bands[i].Width;
            }

            int median = bands.FindIndex(band => band.Kind == BandKind.Median);
            if (median >= 0)
            {
                _crownCenter = (edges[median] + edges[median + 1]) / 2;
                _crownFlat = bands[median].Width / 2;
            }

            BandEdges = edges;
            CarriagewayHalf = half;
            Median = median < 0 ? ((double, double)?)null : (edges[median], edges[median + 1]);
            LeftWidth = edges[from];
            RightWidth = -edges[to + 1];
            int leftWalk = bands.FindLastIndex(first, first - from + 1, band => band.Kind == BandKind.Sidewalk);
            int rightWalk = bands.FindIndex(last, to - last + 1, band => band.Kind == BandKind.Sidewalk);
            LeftWalkEdge = leftWalk < 0 ? LeftWidth : edges[leftWalk + 1];
            RightWalkEdge = rightWalk < 0 ? RightWidth : -edges[rightWalk];

            _offset = edges[from];
            _height = BandHeight(bands, from, half);
            for (int i = from; i <= to; i++)
            {
                switch (bands[i].Kind)
                {
                    case BandKind.Lane:
                    case BandKind.Shoulder:
                        AddRoadBand(bands, i, edges);
                        break;
                    case BandKind.Gutter:
                        double level = EdgeHeight(i < first ? half : -half);
                        StepTo(level, SurfaceKind.Side);
                        AddTo(edges[i + 1], level, SurfaceKind.Gutter);
                        break;
                    case BandKind.Sidewalk:
                        AddSidewalk(bands, i, edges[i + 1], i < first, EdgeHeight(i < first ? half : -half));
                        break;
                    default:
                        AddMedian(bands, i, edges[i + 1]);
                        break;
                }
            }
        }

        /// <summary>中心線から左の端までの幅。</summary>
        public double LeftWidth { get; }

        /// <summary>中心線から右の端までの幅。</summary>
        public double RightWidth { get; }

        /// <summary>中心線から、左の歩道の車道側の端までの幅。歩道がなければ <see cref="LeftWidth"/>。</summary>
        internal double LeftWalkEdge { get; }

        /// <summary>中心線から、右の歩道の車道側の端までの幅。歩道がなければ <see cref="RightWidth"/>。</summary>
        internal double RightWalkEdge { get; }

        /// <summary>路肩と分離帯を含む、車道の幅の半分。</summary>
        internal double CarriagewayHalf { get; }

        /// <summary>中央分離帯の、左と右の端の位置。</summary>
        internal (double Left, double Right)? Median { get; }

        /// <summary>帯の境目の位置。左から順に、帯の数より1つ多い。</summary>
        public IReadOnlyList<double> BandEdges { get; }

        /// <summary>面の並び。左から右へ、すき間なくつながる。</summary>
        public IReadOnlyList<SectionStrip> Strips => _strips;

        public IReadOnlyList<SectionLine> Lines => _lines;

        /// <param name="crown">車道の中央を高くして、水を外へ流す形にするか。</param>
        public static SectionLayout Build(RoadSection section, bool crown) =>
            Build(section, new SectionOptions { Crown = crown });

        internal static SectionLayout Build(RoadSection section, SectionOptions options) =>
            new SectionLayout(section, options);

        /// <summary>表面の高さ。道路の外では、近いほうの端の高さ。</summary>
        internal double HeightAt(double offset) => HeightOn(_strips, offset);

        /// <param name="strips">左から順の帯。</param>
        internal static double HeightOn(IReadOnlyList<SectionStrip> strips, double offset)
        {
            foreach (SectionStrip strip in strips)
            {
                if (offset >= strip.LeftOffset)
                {
                    return strip.LeftHeight;
                }

                if (offset > strip.RightOffset)
                {
                    double along = (strip.LeftOffset - offset) / (strip.LeftOffset - strip.RightOffset);
                    return strip.LeftHeight + (strip.RightHeight - strip.LeftHeight) * along;
                }
            }

            return strips[strips.Count - 1].RightHeight;
        }

        internal static bool IsCarriageway(SectionBand band) =>
            band.Kind == BandKind.Lane || band.Kind == BandKind.Shoulder || band.Kind == BandKind.Median;

        private static bool IsRoad(SectionBand band) => band.Kind == BandKind.Lane || band.Kind == BandKind.Shoulder;

        private static int FirstKept(List<SectionBand> bands, int first)
        {
            int kept = first;
            while (kept > 0 && bands[kept - 1].Kind != BandKind.Sidewalk)
            {
                kept--;
            }

            return kept;
        }

        private static int LastKept(List<SectionBand> bands, int last)
        {
            int kept = last;
            while (kept < bands.Count - 1 && bands[kept + 1].Kind != BandKind.Sidewalk)
            {
                kept++;
            }

            return kept;
        }

        private static bool HasKerbToward(List<SectionBand> bands, int neighbour) =>
            neighbour >= 0 && neighbour < bands.Count
            && (IsRoad(bands[neighbour]) || bands[neighbour].Kind == BandKind.Gutter);

        private double EdgeHeight(double offset) =>
            _options.Crown ? -CrownSlope * Math.Max(0, Math.Abs(offset - _crownCenter) - _crownFlat) : 0;

        /// <summary>いちばん左の帯の、左端の高さ。</summary>
        private double BandHeight(List<SectionBand> bands, int index, double half)
        {
            switch (bands[index].Kind)
            {
                case BandKind.Sidewalk:
                    return EdgeHeight(half) + _section.SidewalkHeight;
                case BandKind.Median:
                    return MedianHeight();
                default:
                    return EdgeHeight(half);
            }
        }

        private double MedianHeight() => _options.KerbShape ? _section.KerbHeight : _section.SidewalkHeight;

        private void AddTo(double offset, double height, SurfaceKind surface, bool isDashed = false)
        {
            _strips.Add(new SectionStrip(surface, isDashed, _offset, _height, offset, height));
            _offset = offset;
            _height = height;
        }

        /// <summary>縦の面で、高さだけを変える。</summary>
        private void StepTo(double height, SurfaceKind surface, bool always = false)
        {
            if (always || Math.Abs(height - _height) > Tolerance)
            {
                AddTo(_offset, height, surface);
            }
        }

        private void AddRoadBand(List<SectionBand> bands, int index, double[] edges)
        {
            StepTo(EdgeHeight(_offset), SurfaceKind.Side);

            double end = edges[index + 1];
            if (!_section.HasLineAfter(index))
            {
                AddRoadTo(end, SurfaceKind.Asphalt, false);
                return;
            }

            LineRole role = FindRole(bands[index], bands[index + 1]);
            LineChoice line = ChooseLine(bands, index, role);
            bool isPainted = line.Style == LineStyle.Solid || line.Style == LineStyle.Dashed;
            if (isPainted)
            {
                _lines.Add(new SectionLine(role, end, line.Style, line.Color));
            }

            if (!_options.Lines)
            {
                AddRoadTo(end, SurfaceKind.Asphalt, false);
                return;
            }

            // 線がない境目でも帯は分けておく。線が途中で変わる道路で、点の並びをそろえるため。
            SurfaceKind paint = line.Color == LineColor.Orange ? SurfaceKind.OrangeLine : SurfaceKind.WhiteLine;
            bool isDashed = line.Style == LineStyle.Dashed;
            bool isVisible = isPainted && (!isDashed || _options.DashedLines);
            double lineHalf = Math.Min(LineWidth, Math.Min(bands[index].Width, bands[index + 1].Width)) / 2;
            AddRoadTo(end + lineHalf, SurfaceKind.Asphalt, false);
            AddRoadTo(end - lineHalf, isVisible ? paint : SurfaceKind.Asphalt, isVisible && isDashed);
        }

        /// <summary>車道の面を足す。勾配が変わる中央をまたぐときは、そこで分ける。</summary>
        private void AddRoadTo(double end, SurfaceKind surface, bool isDashed)
        {
            if (_options.Crown && _crownFlat == 0 && _offset > _crownCenter + Tolerance && end < _crownCenter - Tolerance)
            {
                AddTo(_crownCenter, 0, surface, isDashed);
            }

            if (_offset - end > Tolerance)
            {
                AddTo(end, EdgeHeight(end), surface, isDashed);
            }
        }

        private void AddSidewalk(List<SectionBand> bands, int index, double end, bool isLeft, double road)
        {
            double sidewalk = road + _section.SidewalkHeight;
            bool hasLeftKerb = _options.KerbShape && HasKerbToward(bands, index - 1);
            bool hasRightKerb = _options.KerbShape && HasKerbToward(bands, index + 1);
            double kerbWidth = KerbWidth(bands[index], hasLeftKerb && hasRightKerb);
            SideOptions side = isLeft ? _options.Left : _options.Right;
            double roadSide = SnapTo(road, road + _section.KerbHeight * (1 - side.KerbDrop));
            double walkSide = SnapTo(
                sidewalk,
                road + _section.KerbHeight + (_section.SidewalkHeight - _section.KerbHeight) * side.KerbDrop);
            SurfaceKind kerb = side.IsKerbGone ? SurfaceKind.Sidewalk : SurfaceKind.Kerb;

            if (hasLeftKerb)
            {
                StepTo(roadSide, SurfaceKind.Kerb, true);
                AddTo(_offset - kerbWidth, walkSide, kerb);
                StepTo(sidewalk, SurfaceKind.Kerb, true);
            }
            else
            {
                StepTo(sidewalk, SurfaceKind.Kerb);
            }

            double walkEnd = hasRightKerb ? end + kerbWidth : end;
            if (_offset - walkEnd > Tolerance)
            {
                AddTo(walkEnd, sidewalk, SurfaceKind.Sidewalk);
            }

            if (hasRightKerb)
            {
                StepTo(walkSide, SurfaceKind.Kerb, true);
                AddTo(end, roadSide, kerb);
                StepTo(road, SurfaceKind.Kerb, true);
            }
            else if (index + 1 < bands.Count && HasKerbToward(bands, index + 1))
            {
                StepTo(road, SurfaceKind.Kerb);
            }
        }

        /// <summary>計算の誤差だけの段差をなくす。残すと、誤差の符号しだいで、下げた縁石の面の向きが裏返る。</summary>
        private static double SnapTo(double target, double height) =>
            Math.Abs(height - target) < Tolerance ? target : height;

        private void AddMedian(List<SectionBand> bands, int index, double end)
        {
            if (_options.CutsMedian)
            {
                AddTo(end, EdgeHeight(end), SurfaceKind.Asphalt);
                return;
            }

            double top = MedianHeight();
            bool hasLeftKerb = _options.KerbShape && HasKerbToward(bands, index - 1);
            bool hasRightKerb = _options.KerbShape && HasKerbToward(bands, index + 1);
            double kerbWidth = KerbWidth(bands[index], hasLeftKerb && hasRightKerb);
            StepTo(top, SurfaceKind.Kerb);
            if (hasLeftKerb)
            {
                AddTo(_offset - kerbWidth, top, SurfaceKind.Kerb);
            }

            double middleEnd = hasRightKerb ? end + kerbWidth : end;
            if (_offset - middleEnd > Tolerance)
            {
                AddTo(middleEnd, top, SurfaceKind.Median);
            }

            if (hasRightKerb)
            {
                AddTo(end, top, SurfaceKind.Kerb);
            }

            if (index + 1 < bands.Count && IsRoad(bands[index + 1]))
            {
                StepTo(EdgeHeight(end), SurfaceKind.Kerb);
            }
        }

        private double KerbWidth(SectionBand band, bool isOnBothSides) =>
            Math.Min(_section.KerbWidth, isOnBothSides ? band.Width / 2 : band.Width);

        /// <summary>外側線が、道路の左側のものか。中央分離帯があれば、その左か右かで決める。</summary>
        /// <param name="index">線の左の帯の番号。</param>
        internal static bool IsLeftOuterLine(List<SectionBand> bands, int index)
        {
            int median = bands.FindIndex(band => band.Kind == BandKind.Median);
            return median < 0 ? bands[index + 1].Kind == BandKind.Lane : index < median;
        }

        internal static LineRole FindRole(SectionBand left, SectionBand right)
        {
            if (left.Kind != right.Kind)
            {
                return LineRole.Outer;
            }

            bool isOpposite = left.Direction != right.Direction
                && left.Direction != LaneDirection.Both && right.Direction != LaneDirection.Both;
            return isOpposite ? LineRole.Center : LineRole.Lane;
        }

        private LineChoice ChooseLine(List<SectionBand> bands, int index, LineRole role)
        {
            SectionBand left = bands[index];
            SectionBand right = bands[index + 1];
            LineChoice? place = role == LineRole.Center ? _options.CenterLine
                : role == LineRole.Lane ? _options.LaneLine
                : IsLeftOuterLine(bands, index) ? _options.Left.OuterLine : _options.Right.OuterLine;
            LineChoice choice = place ?? new LineChoice(left.RightLine, left.RightLineColor);
            return choice.Style == LineStyle.Auto
                ? new LineChoice(AutomaticStyle(left, right, role), choice.Color)
                : choice;
        }

        private LineStyle AutomaticStyle(SectionBand left, SectionBand right, LineRole role)
        {
            switch (role)
            {
                case LineRole.Outer:
                    return LineStyle.Solid;
                case LineRole.Center:
                    if (_laneWidth < CenterLineRoadWidth - Tolerance)
                    {
                        return LineStyle.None;
                    }

                    return _laneCount >= LaneLineCount ? LineStyle.Solid : LineStyle.Dashed;
                default:
                    bool isShared = left.Direction == LaneDirection.Both || right.Direction == LaneDirection.Both;
                    return _laneCount >= LaneLineCount && !isShared ? LineStyle.Dashed : LineStyle.None;
            }
        }
    }
}
