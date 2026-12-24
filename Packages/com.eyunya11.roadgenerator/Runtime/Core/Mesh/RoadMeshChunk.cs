using System.Collections.Generic;

namespace RoadGenerator.Core
{
    /// <summary>道路を長さで区切った1つ分のメッシュ。</summary>
    public sealed class RoadMeshChunk
    {
        internal RoadMeshChunk(double startDistance, double endDistance, IReadOnlyList<RoadMeshPart> parts)
        {
            StartDistance = startDistance;
            EndDistance = endDistance;
            Parts = parts;
        }

        public double StartDistance { get; }

        public double EndDistance { get; }

        /// <summary>面の種類ごとのメッシュ。</summary>
        public IReadOnlyList<RoadMeshPart> Parts { get; }
    }
}
