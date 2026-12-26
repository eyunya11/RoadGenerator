using System.Collections.Generic;

namespace RoadGenerator.Core
{
    /// <summary>停止線。</summary>
    internal static class StopLineMarks
    {
        private const double Tolerance = 1e-9;

        /// <param name="lanes">入る車線の、左と右の端の位置。左から順。隣り合う車線は、1本の線にする。</param>
        public static IEnumerable<RoadMark> Create(
            RoadShape shape, double start, double end, IReadOnlyList<(double Left, double Right)> lanes)
        {
            for (int i = 0; i < lanes.Count; i++)
            {
                double left = lanes[i].Left;
                while (i + 1 < lanes.Count && lanes[i].Right - lanes[i + 1].Left < Tolerance)
                {
                    i++;
                }

                yield return CrosswalkMarks.Across(shape, start, end, left, lanes[i].Right, SurfaceKind.WhiteLine);
            }
        }
    }
}
