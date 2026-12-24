using System.Collections.Generic;
using System.Linq;

namespace RoadGenerator.Core
{
    /// <summary>高さをまっすぐ結んだ折れ線。</summary>
    internal sealed class HeightLine
    {
        private readonly List<double> _distances = new List<double>();
        private readonly List<double> _heights = new List<double>();

        /// <param name="points">距離の順。2つ以上。</param>
        public HeightLine(IEnumerable<(double Distance, double Height)> points)
        {
            foreach ((double distance, double height) in points)
            {
                Add(distance, height);
            }
        }

        /// <summary>道路の端と角だけを結ぶ。高さの点を、端や角と一緒に上げ下げするために使う。</summary>
        public HeightLine(RoadNetwork network, Road road, PlanCurve plan)
        {
            Add(0, network.FindNode(road.StartNodeId).Position.Y);
            foreach (SolvedCorner corner in plan.Corners)
            {
                Add(corner.MiddleDistance, road.Corners[corner.Index].Position.Y);
            }

            Add(plan.Length, network.FindNode(road.EndNodeId).Position.Y);
        }

        /// <summary>前の折れ線から、点ごとに高さがどれだけ変わったか。点の場所は、この折れ線のもの。</summary>
        /// <param name="before">点の数が同じもの。</param>
        public HeightLine RiseFrom(HeightLine before) => new HeightLine(
            _distances.Select((distance, i) => (distance, _heights[i] - before._heights[i])));

        /// <summary>点の数。同じ場所に続く角は、1つに数える。</summary>
        public int Count => _distances.Count;

        public double At(double distance)
        {
            int i = 1;
            while (i + 1 < _distances.Count && distance > _distances[i])
            {
                i++;
            }

            double size = _distances[i] - _distances[i - 1];
            double part = size > 0 ? (distance - _distances[i - 1]) / size : 0;
            return _heights[i - 1] + (_heights[i] - _heights[i - 1]) * part;
        }

        private void Add(double distance, double height)
        {
            _distances.Add(distance);
            _heights.Add(height);
        }
    }
}
