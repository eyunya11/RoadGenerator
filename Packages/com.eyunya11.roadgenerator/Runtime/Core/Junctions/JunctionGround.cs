using System;
using System.Collections.Generic;
using System.Linq;

namespace RoadGenerator.Core
{
    /// <summary>交差点の車道の高さを調べる。</summary>
    internal sealed class JunctionGround
    {
        // 面の境目の上の点も、どちらかの面に入るようにする。
        private const double Edge = 1e-3;
        private const double SmallestArea = 1e-9;

        private readonly Vec3 _origin;
        private readonly List<(Vec3 A, Vec3 AB, Vec3 AC, double Area)> _triangles =
            new List<(Vec3 A, Vec3 AB, Vec3 AC, double Area)>();

        public JunctionGround(Junction junction)
        {
            var parts = new JunctionParts(junction, MeshQuality.Collision);
            var chunk = new RoadMeshChunkBuilder(true);
            parts.Surface.AddTo(chunk);
            _origin = parts.Origin;
            foreach (RoadMeshPart part in chunk.Build().Where(part => part.Surface == SurfaceKind.Asphalt))
            {
                for (int i = 0; i < part.Indices.Length; i += 3)
                {
                    Vec3 a = PointAt(part, part.Indices[i]);
                    Vec3 ab = PointAt(part, part.Indices[i + 1]) - a;
                    Vec3 ac = PointAt(part, part.Indices[i + 2]) - a;
                    double area = Vec2.Cross(ab.Plan, ac.Plan);
                    if (Math.Abs(area) > SmallestArea)
                    {
                        _triangles.Add((a, ab, ac, area));
                    }
                }
            }
        }

        /// <summary>高さを路面に合わせる。車道の外では変えない。</summary>
        /// <returns>点と、車道の外にある点の数。</returns>
        public (IReadOnlyList<Vec3> Points, int Outside) Drop(IReadOnlyList<Vec3> points)
        {
            int outside = 0;
            Vec3[] dropped = points.Select(point =>
            {
                Vec3? found = Find(point);
                outside += found == null ? 1 : 0;
                return found ?? point;
            }).ToArray();
            return (dropped, outside);
        }

        private Vec3? Find(Vec3 point)
        {
            Vec2 position = (point - _origin).Plan;
            foreach ((Vec3 a, Vec3 ab, Vec3 ac, double area) in _triangles)
            {
                Vec2 gap = position - a.Plan;
                double u = Vec2.Cross(gap, ac.Plan) / area;
                double v = Vec2.Cross(ab.Plan, gap) / area;
                if (u >= -Edge && v >= -Edge && u + v <= 1 + Edge)
                {
                    return new Vec3(point.Plan, _origin.Y + a.Y + u * ab.Y + v * ac.Y);
                }
            }

            return null;
        }

        private static Vec3 PointAt(RoadMeshPart part, int index) => new Vec3(
            part.Positions[index * 3], part.Positions[index * 3 + 1], part.Positions[index * 3 + 2]);
    }
}
