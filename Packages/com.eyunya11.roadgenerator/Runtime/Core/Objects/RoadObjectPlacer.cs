using System;
using System.Collections.Generic;
using System.Linq;

namespace RoadGenerator.Core
{
    /// <summary>街路樹や街灯を、道路に沿って並べる。</summary>
    public static class RoadObjectPlacer
    {
        /// <summary>とがる角の内側で、自分の道路にこれより近づく物は置かない（m）。</summary>
        private const double SmallestIntrusion = 0.01;

        /// <summary>交差点の口に、これより近い所には置かない（m）。</summary>
        private const double MouthMargin = 2;

        private static readonly RoadObjectKind[] Kinds = { RoadObjectKind.StreetTree, RoadObjectKind.StreetLight };
        private static readonly RoadSide[] Sides = { RoadSide.Left, RoadSide.Right };

        /// <returns>種類、左右、距離の順。同じ入力なら、同じ結果になる。</returns>
        public static IReadOnlyList<PlacedObject> Place(
            RoadShape shape, RoadType type, IReadOnlyList<RoadRange> ranges, MeshQuality quality) =>
            Place(shape, type, ranges, quality, Array.Empty<RoadGap>());

        /// <param name="gaps">交差点に入る区間。中と、口のそばには置かない。</param>
        /// <returns>種類、左右、距離の順。同じ入力なら、同じ結果になる。</returns>
        public static IReadOnlyList<PlacedObject> Place(
            RoadShape shape, RoadType type, IReadOnlyList<RoadRange> ranges, MeshQuality quality,
            IReadOnlyList<RoadGap> gaps)
        {
            var placed = new List<PlacedObject>();
            if (!quality.Objects)
            {
                return placed;
            }

            var plan = new SectionPlan(type, ranges, quality, shape.Length);
            foreach (RoadObjectKind kind in Kinds)
            {
                RoadObjectRow row = type.RowFor(kind);
                if (!row.IsValid)
                {
                    continue;
                }

                foreach (RoadSide side in Sides)
                {
                    AddRow(placed, shape, plan, gaps, kind, row, side);
                }
            }

            return placed;
        }

        private static void AddRow(
            List<PlacedObject> placed, RoadShape shape, SectionPlan plan, IReadOnlyList<RoadGap> gaps,
            RoadObjectKind kind, RoadObjectRow row, RoadSide side)
        {
            for (int i = 0; (i + 0.5) * row.Spacing < shape.Length - RoadSampler.SameDistance; i++)
            {
                double distance = (i + 0.5) * row.Spacing;
                if (!(plan.ObjectsAt(kind, distance, side) ?? row.IsOnAt(side)) || !Fits(kind, plan.FormAt(distance))
                    || gaps.Any(gap => gap.Start - MouthMargin < distance && distance < gap.End + MouthMargin))
                {
                    continue;
                }

                SectionLayout layout = plan.PieceAt(distance).At(distance).Layout;
                double toLeft = side == RoadSide.Left ? 1 : -1;
                double offset = (side == RoadSide.Left ? layout.LeftWalkEdge : layout.RightWalkEdge) + row.EdgeDistance;
                RoadPoint point = shape.PointAt(distance);
                Vec2 outward = point.Direction.Left() * toLeft;
                Vec2 position = point.Position.Plan + outward * offset;
                if (shape.Plan.Nearest(position).Gap >= offset - SmallestIntrusion)
                {
                    double height = point.Position.Y + layout.HeightAt(offset * toLeft);
                    placed.Add(new PlacedObject(kind, side, distance, new Vec3(position, height), outward * -1));
                }
            }
        }

        private static bool Fits(RoadObjectKind kind, RoadForm form) =>
            form != RoadForm.Tunnel && (kind != RoadObjectKind.StreetTree || form != RoadForm.Bridge);
    }
}
