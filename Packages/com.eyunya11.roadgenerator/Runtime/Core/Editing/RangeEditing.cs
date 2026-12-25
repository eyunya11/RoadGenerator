using System;
using System.Collections.Generic;
using System.Linq;

namespace RoadGenerator.Core
{
    /// <summary>場所ごとの変更を、画面で足したり伸び縮みさせたりするための計算。</summary>
    public static class RangeEditing
    {
        /// <summary>範囲の長さの下限（m）。</summary>
        public const double ShortestLength = 1;

        /// <summary>足したばかりの範囲の長さ（m）。</summary>
        public const double NewLength = 10;

        private const double Step = 0.5;
        private const double SearchStep = 1;
        private const int SearchCount = 40;

        /// <summary>そこを真ん中にした範囲を作る。道路からはみ出す分はずらす。中身は、足すとすぐに見た目が変わるもの。</summary>
        public static RoadRange CreateAt(RoadShape shape, double distance, RangeKind kind, RoadSide side)
        {
            RoadRange range = Create(shape, distance, NewLength, kind, side);
            switch (kind)
            {
                case RangeKind.CenterLine:
                case RangeKind.LaneLine:
                    range.Style = LineStyle.Solid;
                    range.Color = LineColor.Orange;
                    break;
                case RangeKind.OuterLine:
                    range.Style = LineStyle.None;
                    break;
                case RangeKind.Form:
                    range.Form = RoadForm.Bridge;
                    break;
            }

            return range;
        }

        /// <summary>
        /// そこを真ん中にした、街路樹などの範囲を作る。物は間隔ごとにしか立たないので、いちばん近い1つが入る長さにする。
        /// 置くかなくすかは、呼んだ側が決める。
        /// </summary>
        public static RoadRange CreateObjects(
            RoadShape shape, RoadType type, RoadObjectKind kind, double distance, RoadSide side)
        {
            RoadRange range = Create(shape, distance, Math.Max(NewLength, type.RowFor(kind).Spacing), RangeKind.Objects, side);
            range.Object = kind;
            return range;
        }

        /// <summary>左右を選べる変更か。線と形は、道路に1つしかない。</summary>
        public static bool HasSide(RangeKind kind) =>
            kind != RangeKind.CenterLine && kind != RangeKind.LaneLine && kind != RangeKind.Form;

        /// <summary>道路の左右どちらにあるか。</summary>
        public static RoadSide SideAt(RoadShape shape, Vec3 position)
        {
            PlanPoint point = shape.Plan.PointAt(shape.Plan.Nearest(position.Plan).Distance);
            return Vec2.Dot(position.Plan - point.Position, point.Direction.Left()) >= 0 ? RoadSide.Left : RoadSide.Right;
        }

        /// <summary>その断面に、変えられるものがあるか。</summary>
        public static bool CanChange(RoadSection section, RangeKind kind, RoadSide side)
        {
            List<SectionBand> bands = section.Bands;
            switch (kind)
            {
                case RangeKind.NoKerb:
                case RangeKind.NoSidewalk:
                    int first = bands.FindIndex(SectionLayout.IsCarriageway);
                    int last = bands.FindLastIndex(SectionLayout.IsCarriageway);
                    return HasSide(
                        bands.Take(first).Any(IsSidewalk), bands.Skip(last + 1).Any(IsSidewalk));
                case RangeKind.CenterLine:
                    return Lines(LineRole.Center).Any();
                case RangeKind.LaneLine:
                    return Lines(LineRole.Lane).Any();
                case RangeKind.OuterLine:
                    return HasSide(
                        Lines(LineRole.Outer).Any(index => SectionLayout.IsLeftOuterLine(bands, index)),
                        Lines(LineRole.Outer).Any(index => !SectionLayout.IsLeftOuterLine(bands, index)));
                default:
                    return true;
            }

            IEnumerable<int> Lines(LineRole role) => Enumerable.Range(0, bands.Count).Where(index =>
                section.HasLineAfter(index) && SectionLayout.FindRole(bands[index], bands[index + 1]) == role);

            bool HasSide(bool left, bool right) =>
                (left && side != RoadSide.Right) || (right && side != RoadSide.Left);

            static bool IsSidewalk(SectionBand band) => band.Kind == BandKind.Sidewalk;
        }

        /// <summary>その場所で使う断面。</summary>
        public static RoadSection SectionAt(
            RoadShape shape, RoadType type, IReadOnlyList<RoadRange> ranges, double distance) =>
            type.SectionFor(PlanFor(shape, type, ranges).FormAt(distance));

        /// <summary>種類と場所ごとの変更で、そこに物を置くことになっているか。両側なら、左右ともか。</summary>
        public static bool HasObjects(
            RoadShape shape, RoadType type, IReadOnlyList<RoadRange> ranges, RoadObjectKind kind, double distance,
            RoadSide side)
        {
            SectionPlan plan = PlanFor(shape, type, ranges);
            RoadObjectRow row = type.RowFor(kind);
            return (side == RoadSide.Right || Has(RoadSide.Left)) && (side == RoadSide.Left || Has(RoadSide.Right));

            bool Has(RoadSide one) => plan.ObjectsAt(kind, distance, one) ?? row.IsOnAt(one);
        }

        /// <summary>選んだ範囲の両端。始まり、終わりの順。範囲を選んでいなければ空。</summary>
        public static IReadOnlyList<RangeHandle> HandlesOf(RoadIndex index, RoadSelection selection)
        {
            if (selection.RangeIndex < 0)
            {
                return Array.Empty<RangeHandle>();
            }

            int roadId = selection.RoadIds.First();
            RoadShape shape = index.Shape(roadId);
            List<RoadRange> ranges = index.Network.FindRoad(roadId)?.Ranges;
            if (shape == null || selection.RangeIndex >= ranges.Count)
            {
                return Array.Empty<RangeHandle>();
            }

            RoadRange range = ranges[selection.RangeIndex];
            double offset = OffsetOf(range, index.HalfWidth(roadId));
            return new[] { Create(true, range.Start), Create(false, range.End) };

            RangeHandle Create(bool isStart, double distance) => new RangeHandle(
                roadId, selection.RangeIndex, isStart, offset,
                PointAt(shape, Math.Max(0, Math.Min(shape.Length, distance)), offset));
        }

        /// <summary>範囲を描く位置。中心線から左へ測る。</summary>
        public static double OffsetOf(RoadRange range, double halfWidth) =>
            !HasSide(range.Kind) || range.Side == RoadSide.Both ? 0 : range.Side == RoadSide.Left ? halfWidth : -halfWidth;

        /// <summary>道路に沿った線の上の点。</summary>
        /// <param name="offset">線の位置。中心線から左へ測る。</param>
        public static Vec3 PointAt(RoadShape shape, double distance, double offset) =>
            RoadSampler.Edge(shape.PointAt(distance), offset);

        /// <summary>道路に沿った線の上で、光線にいちばん近い所を探す。坂の上でもずれない。</summary>
        /// <param name="offset">線の位置。中心線から左へ測る。</param>
        public static double DistanceAt(RoadShape shape, double offset, Ray3 ray)
        {
            int count = Math.Max(1, (int)Math.Ceiling(shape.Length / SearchStep));
            double step = shape.Length / count;
            double best = 0;
            double bestGap = double.PositiveInfinity;
            for (int i = 0; i <= count; i++)
            {
                double gap = GapAt(i * step);
                if (gap < bestGap)
                {
                    best = i * step;
                    bestGap = gap;
                }
            }

            double low = Math.Max(0, best - step);
            double high = Math.Min(shape.Length, best + step);
            for (int i = 0; i < SearchCount; i++)
            {
                double third = (high - low) / 3;
                if (GapAt(low + third) < GapAt(high - third))
                {
                    high -= third;
                }
                else
                {
                    low += third;
                }
            }

            return (low + high) / 2;

            double GapAt(double distance) => ray.GapTo(PointAt(shape, distance, offset));
        }

        /// <summary>範囲の端を動かす先。道路の端とほかの範囲の端に吸い付き、もう片方の端は追い越さない。</summary>
        /// <param name="reach">吸い付く距離（m）。</param>
        /// <param name="isFree">吸い付きと丸めを止めるか。</param>
        public static double MoveTo(
            RoadShape shape, Road road, int index, bool isStart, double distance, double reach, bool isFree)
        {
            double length = shape.Length;
            double target = distance;
            if (!isFree)
            {
                double nearest = road.Ranges.Where((_, i) => i != index)
                    .SelectMany(range => new[] { range.Start, range.End }).Append(0).Append(length)
                    .OrderBy(end => Math.Abs(end - distance)).First();
                target = Math.Abs(nearest - distance) <= reach ? nearest : Math.Round(distance / Step) * Step;
            }

            double shortest = Math.Min(ShortestLength, length);
            return isStart
                ? Math.Max(0, Math.Min(Math.Min(length, road.Ranges[index].End) - shortest, target))
                : Math.Min(length, Math.Max(Math.Max(0, road.Ranges[index].Start) + shortest, target));
        }

        private static RoadRange Create(
            RoadShape shape, double distance, double wanted, RangeKind kind, RoadSide side)
        {
            double length = Math.Min(wanted, shape.Length);
            double start = Math.Max(0, Math.Min(shape.Length - length, distance - length / 2));
            return new RoadRange
            {
                Start = start, End = start + length, Kind = kind, Side = HasSide(kind) ? side : RoadSide.Both,
            };
        }

        private static SectionPlan PlanFor(RoadShape shape, RoadType type, IReadOnlyList<RoadRange> ranges) =>
            new SectionPlan(type, ranges, MeshQuality.Realistic, shape.Length);
    }
}
