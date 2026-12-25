using System;
using System.Collections.Generic;
using System.Linq;

namespace RoadGenerator.Core
{
    /// <summary>交差点に入る、道路の1区間。道路のメッシュと同じ場所に、同じ断面を置く。</summary>
    internal sealed class JunctionStretch
    {
        private const double Tolerance = 1e-9;

        private readonly double[] _distances;
        private readonly RoadFrame[] _frames;
        private readonly Vec2[] _centers;
        private readonly SectionPlan _sections;

        /// <param name="required">必ず断面を置く距離。</param>
        /// <param name="origin">メッシュの原点。</param>
        public JunctionStretch(
            JunctionRoad road, RoadGap gap, IEnumerable<double> required, MeshQuality quality, Vec3 origin)
        {
            Road = road;
            Gap = gap;
            _sections = new SectionPlan(road.Type, road.Ranges, quality, road.Shape.Length);
            double left = _sections.LeftWidth;
            double right = _sections.RightWidth;
            double[] keys = required.Concat(_sections.Breaks)
                .Concat(RoadFrames.TaperDistances(road.Shape.Plan, left, right)).ToArray();
            _distances = RoadSampler.Sample(
                road.Shape, quality.CurveError, left, right, keys, gap.Start, gap.End);
            _frames = RoadFrames.Create(road.Shape, _distances, left, right, origin);
            _centers = _frames.Select(frame => frame.Position.Plan).ToArray();
        }

        public JunctionRoad Road { get; }

        public RoadGap Gap { get; }

        /// <summary>断面の数。</summary>
        public int Count => _distances.Length;

        public double DistanceAt(int index) => _distances[index];

        /// <summary>その場所に塗られている線。</summary>
        public IReadOnlyList<PaintedLine> LinesAt(double distance) =>
            PaintedLine.On(_sections.PieceAt(distance).Middle.Layout);

        /// <summary>道路に沿った距離と、中心線から左への位置。区間の外は、まっすぐ延ばして測る。</summary>
        public (double Distance, double Left) Locate(Vec2 position)
        {
            double nearest = double.PositiveInfinity;
            int best = 0;
            double along = 0;
            int last = _centers.Length - 2;
            for (int i = 0; i <= last; i++)
            {
                Vec2 line = _centers[i + 1] - _centers[i];
                Vec2 gap = position - _centers[i];
                double place = Vec2.Dot(gap, line) / Vec2.Dot(line, line);
                double inside = Math.Max(0, Math.Min(1, place));
                Vec2 away = gap - line * inside;
                double squared = Vec2.Dot(away, away);
                if (squared < nearest)
                {
                    nearest = squared;
                    best = i;
                    along = (place < 0 && i > 0) || (place > 1 && i < last) ? inside : place;
                }
            }

            Vec2 nearestLine = _centers[best + 1] - _centers[best];
            return (
                _distances[best] + (_distances[best + 1] - _distances[best]) * along,
                Vec2.Dot(position - _centers[best] - nearestLine * along, nearestLine.Left().Normalized()));
        }

        /// <summary>いちばん近い断面の番号。</summary>
        public int IndexOf(double distance)
        {
            int index = Array.BinarySearch(_distances, distance);
            if (index >= 0)
            {
                return index;
            }

            int after = Math.Min(~index, _distances.Length - 1);
            int before = Math.Max(after - 1, 0);
            return distance - _distances[before] < _distances[after] - distance ? before : after;
        }

        /// <summary>車道の縁と、その外側の断面。縁を位置0とし、進む向きの左が外になる。</summary>
        /// <param name="index">断面の番号。</param>
        /// <param name="next">断面の決め方を選ぶ、隣の断面の番号。</param>
        /// <param name="side">左の縁なら1、右の縁なら-1。</param>
        public (RoadFrame Frame, StripProfile Profile) EdgeAt(int index, int next, int side)
        {
            SectionProfile whole = ProfileAt(index, next);
            double half = whole.Layout.CarriagewayHalf;
            IEnumerable<SectionStrip> strips = side > 0 ? whole.Strips : Mirror(whole.Strips);
            SectionStrip[] all = strips.ToArray();
            double edge = all.First(strip => strip.RightOffset < half - Tolerance).LeftHeight;
            IEnumerable<SectionStrip> outer = all.Where(strip => strip.RightOffset >= half - Tolerance)
                .Select(strip => new SectionStrip(
                    strip.Surface, false, strip.LeftOffset - half, strip.LeftHeight - edge,
                    strip.RightOffset - half, strip.RightHeight - edge));
            double bottom = (side > 0 ? whole.LeftBottom : whole.RightBottom) - edge;
            return (_frames[index].MoveTo(side * half, edge, side),
                new StripProfile(outer, bottom, -SectionProfile.SideDepth));
        }

        /// <summary>車道の断面。線は引かない。</summary>
        /// <param name="sign">始点へ向かって進むなら-1。</param>
        /// <param name="cutsMedian">中央分離帯を、車道の高さで埋めるか。</param>
        public (RoadFrame Frame, StripProfile Profile) RoadAt(int index, int next, int sign, bool cutsMedian)
        {
            SectionLayout layout = ProfileAt(index, next).Layout;
            double half = layout.CarriagewayHalf;
            var strips = new List<SectionStrip>();
            foreach (SectionStrip strip in layout.Strips.Where(
                strip => strip.RightOffset < half - Tolerance && strip.LeftOffset > -half + Tolerance))
            {
                if (cutsMedian && IsMedian(layout, strip))
                {
                    (double left, double right) = layout.Median.Value;
                    if (strips.Count == 0 || strips[strips.Count - 1].RightOffset > right + Tolerance)
                    {
                        strips.Add(new SectionStrip(SurfaceKind.Asphalt, false, left, 0, right, 0));
                    }

                    continue;
                }

                bool isLine = strip.Surface == SurfaceKind.WhiteLine || strip.Surface == SurfaceKind.OrangeLine;
                strips.Add(new SectionStrip(
                    isLine ? SurfaceKind.Asphalt : strip.Surface, false,
                    strip.LeftOffset, strip.LeftHeight, strip.RightOffset, strip.RightHeight));
            }

            return (_frames[index].MoveTo(0, 0, sign),
                new StripProfile(sign > 0 ? strips : Mirror(strips), 0, 0));
        }

        /// <summary>中央分離帯だけの断面。なければ null。</summary>
        public StripProfile MedianAt(int index)
        {
            SectionLayout layout = ProfileAt(index, index).Layout;
            SectionStrip[] strips = layout.Strips.Where(strip => IsMedian(layout, strip)).ToArray();
            return strips.Length == 0 ? null : new StripProfile(strips, 0, 0);
        }

        public RoadFrame FrameAt(int index) => _frames[index];

        private static bool IsMedian(SectionLayout layout, SectionStrip strip) =>
            layout.Median.HasValue && strip.LeftOffset <= layout.Median.Value.Left + Tolerance
            && strip.RightOffset >= layout.Median.Value.Right - Tolerance;

        private static IEnumerable<SectionStrip> Mirror(IReadOnlyList<SectionStrip> strips) =>
            strips.Reverse().Select(strip => new SectionStrip(
                strip.Surface, strip.IsDashed, -strip.RightOffset, strip.RightHeight,
                -strip.LeftOffset, strip.LeftHeight));

        private SectionProfile ProfileAt(int index, int next) =>
            _sections.PieceAt((_distances[index] + _distances[next]) / 2).At(_distances[index]);
    }
}
