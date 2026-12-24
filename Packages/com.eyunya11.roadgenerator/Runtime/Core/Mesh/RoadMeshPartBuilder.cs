using System.Collections.Generic;

namespace RoadGenerator.Core
{
    /// <summary>1つの材質の頂点と三角形をためる。</summary>
    internal sealed class RoadMeshPartBuilder
    {
        private const double SmallestArea = 1e-9;

        private readonly SurfaceKind _surface;
        private readonly List<float> _positions = new List<float>();
        private readonly List<float> _normals = new List<float>();
        private readonly List<float> _uvs = new List<float>();
        private readonly List<int> _indices = new List<int>();
        private readonly List<Vec3> _points = new List<Vec3>();

        public RoadMeshPartBuilder(SurfaceKind surface)
        {
            _surface = surface;
        }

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

        /// <returns>三角形がなければ null。</returns>
        public RoadMeshPart Build() => _indices.Count == 0
            ? null
            : new RoadMeshPart(
                _surface, _positions.ToArray(), _normals.ToArray(), _uvs.ToArray(), _indices.ToArray());

        private static void Add(List<float> values, Vec3 value)
        {
            values.Add((float)value.X);
            values.Add((float)value.Y);
            values.Add((float)value.Z);
        }
    }
}
