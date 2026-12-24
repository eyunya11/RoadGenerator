using System.Collections.Generic;

namespace RoadGenerator.Core
{
    /// <summary>道路の端と角の高さだけを、まっすぐ結んだ線。高さの点を、端や角と一緒に上げ下げするために使う。</summary>
    internal sealed class HeightLine
    {
        private readonly List<double> _distances = new List<double>();
        private readonly List<double> _heights = new List<double>();

        public HeightLine(RoadNetwork network, Road road, PlanCurve plan)
        {
            Add(0, network.FindNode(road.StartNodeId).Position.Y);
            foreach (SolvedCorner corner in plan.Corners)
            {
                Add(corner.MiddleDistance, road.Corners[corner.Index].Position.Y);
            }

            Add(plan.Length, network.FindNode(road.EndNodeId).Position.Y);
        }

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
