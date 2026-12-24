using System.Collections.Generic;

namespace RoadGenerator.Core
{
    /// <summary>道路1本分のメッシュ。</summary>
    public sealed class RoadMesh
    {
        internal RoadMesh(Vec3 origin, IReadOnlyList<RoadMeshChunk> chunks)
        {
            Origin = origin;
            Chunks = chunks;
        }

        /// <summary>頂点の位置の基準。道路の始点。</summary>
        public Vec3 Origin { get; }

        public IReadOnlyList<RoadMeshChunk> Chunks { get; }
    }
}
