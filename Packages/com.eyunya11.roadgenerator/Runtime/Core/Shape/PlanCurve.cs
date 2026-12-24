using System;
using System.Collections.Generic;

namespace RoadGenerator.Core
{
    /// <summary>上から見た道路の中心線。</summary>
    public sealed class PlanCurve
    {
        internal PlanCurve(IReadOnlyList<PlanSegment> segments, IReadOnlyList<SolvedCorner> corners)
        {
            Segments = segments;
            Corners = corners;
            Length = segments[segments.Count - 1].EndDistance;
        }

        public double Length { get; }

        public IReadOnlyList<PlanSegment> Segments { get; }

        public IReadOnlyList<SolvedCorner> Corners { get; }

        /// <summary>始点から測った位置。範囲の外を渡すと、近いほうの端を返す。</summary>
        public PlanPoint PointAt(double distance)
        {
            int index = Segments.Count - 1;
            while (index > 0 && Segments[index].StartDistance > distance)
            {
                index--;
            }

            PlanSegment segment = Segments[index];
            return segment.PointAt(Math.Max(0, Math.Min(segment.Length, distance - segment.StartDistance)));
        }

        public PlanNearest Nearest(Vec2 position)
        {
            var best = new PlanNearest(0, position, double.PositiveInfinity);
            foreach (PlanSegment segment in Segments)
            {
                double along = segment.NearestAlong(position);
                Vec2 found = segment.PointAt(along).Position;
                double gap = (found - position).Length;
                if (gap < best.Gap)
                {
                    best = new PlanNearest(segment.StartDistance + along, found, gap);
                }
            }

            return best;
        }
    }
}
