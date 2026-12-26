using System;
using System.Collections.Generic;
using System.Linq;

namespace RoadGenerator.Core
{
    /// <summary>交差点の面の高さを調べる。</summary>
    internal sealed class JunctionGround
    {
        // 面の境目の上の点も、どちらかの面に入るようにする。
        private const double Edge = 1e-3;
        private const double SmallestArea = 1e-9;

        private readonly Vec3 _origin;
        private readonly List<(Vec3 A, Vec3 AB, Vec3 AC, double Area)> _triangles =
            new List<(Vec3 A, Vec3 AB, Vec3 AC, double Area)>();

        private JunctionGround(Vec3 origin, IEnumerable<RoadMeshPart> meshes)
        {
            _origin = origin;
            foreach (RoadMeshPart part in meshes)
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

        /// <summary>車道だけ。</summary>
        public static JunctionGround OfRoadway(JunctionParts parts)
        {
            var chunk = new RoadMeshChunkBuilder(true);
            parts.Surface.AddTo(chunk);
            return new JunctionGround(
                parts.Origin, chunk.Build().Where(part => part.Surface == SurfaceKind.Asphalt));
        }

        /// <summary>縁石と歩道。</summary>
        public static JunctionGround OfWalks(JunctionParts parts)
        {
            var chunk = new RoadMeshChunkBuilder(true);
            foreach (JunctionEdge edge in parts.Edges)
            {
                edge.AddTo(chunk);
            }

            return new JunctionGround(parts.Origin, chunk.Build());
        }

        /// <summary>高さを面に合わせる。面の外では変えない。</summary>
        /// <returns>点と、面の外にある点の数。</returns>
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

        /// <returns>いちばん上の面の上の点。面の外なら null。</returns>
        public Vec3? Find(Vec3 point)
        {
            Vec2 position = (point - _origin).Plan;
            double? highest = null;
            foreach ((Vec3 a, Vec3 ab, Vec3 ac, double area) in _triangles)
            {
                Vec2 gap = position - a.Plan;
                double u = Vec2.Cross(gap, ac.Plan) / area;
                double v = Vec2.Cross(ab.Plan, gap) / area;
                if (u >= -Edge && v >= -Edge && u + v <= 1 + Edge)
                {
                    highest = Math.Max(highest ?? double.NegativeInfinity, a.Y + u * ab.Y + v * ac.Y);
                }
            }

            return highest == null ? (Vec3?)null : new Vec3(point.Plan, _origin.Y + highest.Value);
        }

        private static Vec3 PointAt(RoadMeshPart part, int index) => new Vec3(
            part.Positions[index * 3], part.Positions[index * 3 + 1], part.Positions[index * 3 + 2]);
    }
}
