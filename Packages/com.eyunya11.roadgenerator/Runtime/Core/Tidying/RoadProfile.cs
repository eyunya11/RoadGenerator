using System;
using System.Collections.Generic;
using System.Linq;

namespace RoadGenerator.Core
{
    /// <summary>続いた道路に沿った高さ。勾配のグラフに使う。</summary>
    public sealed class RoadProfile
    {
        private const int Count = 200;

        private RoadProfile(IReadOnlyList<double> distances, IReadOnlyList<double> heights, double steepestGrade)
        {
            Distances = distances;
            Heights = heights;
            SteepestGrade = steepestGrade;
        }

        public IReadOnlyList<double> Distances { get; }

        public IReadOnlyList<double> Heights { get; }

        /// <summary>いちばん急な勾配。進む向きに見て、下り坂なら負。</summary>
        public double SteepestGrade { get; }

        public double Length => Distances[Distances.Count - 1];

        /// <summary>道路の全体を測る。部分の始まりと終わりは見ない。</summary>
        /// <returns>道路が1本もないか、なくなった道路があれば null。</returns>
        public static RoadProfile Along(RoadNetwork network, IRoadTypeSource types, IReadOnlyList<RoadPathPart> parts)
        {
            RoadShape[] shapes = parts.Select(part => network.FindRoad(part.RoadId))
                .Select(road => road == null ? null : RoadShapeBuilder.Build(network, road, types)).ToArray();
            if (shapes.Length == 0 || shapes.Contains(null))
            {
                return null;
            }

            double length = shapes.Sum(shape => shape.Length);
            var distances = new double[Count];
            var heights = new double[Count];
            double steepest = 0;
            int part = 0;
            double before = 0;
            for (int i = 0; i < Count; i++)
            {
                distances[i] = length * i / (Count - 1);
                while (part + 1 < parts.Count && distances[i] > before + shapes[part].Length)
                {
                    before += shapes[part].Length;
                    part++;
                }

                double along = distances[i] - before;
                HeightProfile profile = shapes[part].Heights;
                bool isReversed = parts[part].IsReversed;
                double distance = isReversed ? shapes[part].Length - along : along;
                heights[i] = profile.HeightAt(distance);
                double grade = profile.GradeAt(distance) * (isReversed ? -1 : 1);
                steepest = Math.Abs(grade) > Math.Abs(steepest) ? grade : steepest;
            }

            return new RoadProfile(distances, heights, steepest);
        }
    }
}
