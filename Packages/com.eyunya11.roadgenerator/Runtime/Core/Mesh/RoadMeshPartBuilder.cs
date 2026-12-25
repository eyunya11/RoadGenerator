using System.Collections.Generic;

namespace RoadGenerator.Core
{
    /// <summary>1つの材質の頂点と三角形をためる。</summary>
    internal sealed class RoadMeshPartBuilder
    {
        private const double SmallestArea = 1e-9;

        private readonly List<float> _positions = new List<float>();
        private readonly List<float> _normals = new List<float>();
        private readonly List<float> _uvs = new List<float>();
        private readonly List<int> _indices = new List<int>();
        private readonly List<Vec3> _points = new List<Vec3>();

        public RoadMeshPartBuilder(SurfaceKind surface)
        {
            Surface = surface;
        }

        public SurfaceKind Surface { get; }

        public int VertexCount => _points.Count;

        public int TriangleCount => _indices.Count / 3;

        public Vec3 PointAt(int vertex) => _points[vertex];

        public (int A, int B, int C) TriangleAt(int index) =>
            (_indices[index * 3], _indices[index * 3 + 1], _indices[index * 3 + 2]);

        public int AddVertex(Vec3 position, Vec3 normal, double u, double v)
        {
            _points.Add(position);
            Add(_positions, position);
            Add(_normals, normal);
            _uvs.Add((float)u);
            _uvs.Add((float)v);
            return _points.Count - 1;
        }

        /// <summary>三角形を足す。面積がなければ足さない。</summary>
        public void AddTriangle(int a, int b, int c)
        {
            Vec3 cross = Vec3.Cross(_points[b] - _points[a], _points[c] - _points[a]);
            if (cross.Length > SmallestArea)
            {
                _indices.Add(a);
                _indices.Add(b);
                _indices.Add(c);
            }
        }

        /// <summary>2つの頂点の間に、頂点を足す。</summary>
        /// <param name="along">from なら0、to なら1。</param>
        public int AddBetween(int from, int to, double along, Vec3 position)
        {
            Vec3 normal = NormalAt(from) * (1 - along) + NormalAt(to) * along;
            return AddVertex(
                position, normal * (1 / normal.Length), _uvs[from * 2] + (_uvs[to * 2] - _uvs[from * 2]) * along,
                _uvs[from * 2 + 1] + (_uvs[to * 2 + 1] - _uvs[from * 2 + 1]) * along);
        }

        public int CopyVertex(RoadMeshPartBuilder source, int vertex) => AddVertex(
            source._points[vertex], source.NormalAt(vertex), source._uvs[vertex * 2], source._uvs[vertex * 2 + 1]);

        public void RemoveTriangles(IEnumerable<int> triangles)
        {
            var removed = new HashSet<int>(triangles);
            int index = 0;
            _indices.RemoveAll(_ => removed.Contains(index++ / 3));
        }

        /// <returns>三角形がなければ null。</returns>
        public RoadMeshPart Build() => _indices.Count == 0
            ? null
            : new RoadMeshPart(
                Surface, _positions.ToArray(), _normals.ToArray(), _uvs.ToArray(), _indices.ToArray());

        private Vec3 NormalAt(int vertex) =>
            new Vec3(_normals[vertex * 3], _normals[vertex * 3 + 1], _normals[vertex * 3 + 2]);

        private static void Add(List<float> values, Vec3 value)
        {
            values.Add((float)value.X);
            values.Add((float)value.Y);
            values.Add((float)value.Z);
        }
    }
}
