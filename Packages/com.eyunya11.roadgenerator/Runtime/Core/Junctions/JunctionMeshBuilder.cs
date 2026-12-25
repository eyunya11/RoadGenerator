namespace RoadGenerator.Core
{
    /// <summary>交差点のメッシュを作る。口では、同じ画質の道路のメッシュと頂点が重なる。</summary>
    public static class JunctionMeshBuilder
    {
        /// <param name="index">交差点を求めたときと同じもの。</param>
        /// <returns>区切りは1つ。</returns>
        public static RoadMesh Build(RoadIndex index, Junction junction, MeshQuality quality)
        {
            var parts = new JunctionParts(junction, quality);
            var chunk = new RoadMeshChunkBuilder(true);
            parts.Surface.AddTo(chunk);
            foreach (JunctionEdge edge in parts.Edges)
            {
                edge.AddTo(chunk);
            }

            RoadMeshChunkBuilder.AddMarks(new[] { chunk }, JunctionMarks.Create(parts));
            return new RoadMesh(parts.Origin, new[] { new RoadMeshChunk(0, 0, chunk.Build()) });
        }
    }
}
