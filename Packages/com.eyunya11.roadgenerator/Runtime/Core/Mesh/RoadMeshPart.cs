namespace RoadGenerator.Core
{
    /// <summary>1つの材質で塗る面の集まり。</summary>
    public sealed class RoadMeshPart
    {
        internal RoadMeshPart(SurfaceKind surface, float[] positions, float[] normals, float[] uvs, int[] indices)
        {
            Surface = surface;
            Positions = positions;
            Normals = normals;
            Uvs = uvs;
            Indices = indices;
        }

        public SurfaceKind Surface { get; }

        /// <summary><see cref="RoadMesh.Origin"/> からの差。X、Y、Zの順に並ぶ。</summary>
        public float[] Positions { get; }

        /// <summary>X、Y、Zの順に並ぶ。</summary>
        public float[] Normals { get; }

        /// <summary>横が断面での位置、縦が道路に沿った距離（m）。</summary>
        public float[] Uvs { get; }

        /// <summary>3つで三角形1つ。表から見て時計回り。</summary>
        public int[] Indices { get; }
    }
}
