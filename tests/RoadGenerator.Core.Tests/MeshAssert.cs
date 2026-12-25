using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace RoadGenerator.Core.Tests
{
    /// <summary>メッシュの面積、つながり、向きを調べる。</summary>
    public static class MeshAssert
    {
        private const double Weld = 1e-3;

        // 頂点は単精度なので、300 mほどの道路では位置が0.02 mmほど丸められる。
        private const double Rounding = 1e-4;

        /// <summary>上を向いた三角形の、上から見た面積の合計。</summary>
        public static double TopArea(RoadMesh mesh, params SurfaceKind[] surfaces) =>
            Triangles(mesh)
                .Where(t => t.Normal.Y > 1e-9 && (surfaces.Length == 0 || surfaces.Contains(t.Surface)))
                .Sum(t => t.Normal.Y / 2);

        public static int TriangleCount(RoadMesh mesh) => Triangles(mesh).Count();

        public static double[] Values(RoadMesh mesh) =>
            mesh.Chunks.SelectMany(c => c.Parts).SelectMany(p =>
                new[] { (double)p.Surface }
                    .Concat(p.Positions.Select(v => (double)v))
                    .Concat(p.Normals.Select(v => (double)v))
                    .Concat(p.Uvs.Select(v => (double)v))
                    .Concat(p.Indices.Select(v => (double)v))).ToArray();

        /// <summary>数値、番号、表の向きを確かめる。</summary>
        public static void IsValid(RoadMesh mesh)
        {
            Assert.That(Values(mesh).Any(v => double.IsNaN(v) || double.IsInfinity(v)), Is.False);
            foreach (RoadMeshPart part in mesh.Chunks.SelectMany(c => c.Parts))
            {
                int count = part.Positions.Length / 3;
                Assert.That(part.Normals.Length, Is.EqualTo(count * 3));
                Assert.That(part.Uvs.Length, Is.EqualTo(count * 2));
                Assert.That(part.Indices, Is.Not.Empty);
                Assert.That(part.Indices.All(i => i >= 0 && i < count));
            }

            foreach (Triangle t in Triangles(mesh))
            {
                double allowed = -Rounding * t.LongestEdge;
                Assert.That(t.Normal.Y, Is.GreaterThan(allowed), $"{t.Surface} が下を向いている");
                foreach (Vec3 normal in t.VertexNormals)
                {
                    double facing = normal.X * t.Normal.X + normal.Y * t.Normal.Y + normal.Z * t.Normal.Z;
                    Assert.That(facing, Is.GreaterThan(allowed), $"{t.Surface} の法線が裏を向いている");
                    Assert.That(normal.Length, Is.EqualTo(1).Within(1e-5));
                }
            }
        }

        /// <summary>1つの三角形だけが使う辺が、側面の下の端にしかないことを確かめる。</summary>
        /// <param name="sideDepth">側面の下の端が、中心より必ず低くなる深さ。歩道や分離帯が高い断面では浅くなる。</param>
        public static void IsClosed(RoadMesh mesh, RoadShape shape, double sideDepth = 0.2)
        {
            foreach ((Vec3 from, Vec3 to) in OpenEdges(Triangles(mesh)))
            {
                foreach (Vec3 p in new[] { from, to })
                {
                    double s = shape.Plan.Nearest(new Vec2(p.X + mesh.Origin.X, p.Z + mesh.Origin.Z)).Distance;
                    double depth = p.Y + mesh.Origin.Y - shape.PointAt(s).Position.Y;
                    Assert.That(depth, Is.LessThan(-sideDepth), $"{s:F2} m の付近にすき間がある");
                }
            }
        }

        /// <summary>1つの三角形だけが使う辺。向きは、三角形の回る向き。</summary>
        public static IReadOnlyList<(Vec3 From, Vec3 To)> OpenEdges(IEnumerable<Triangle> triangles)
        {
            var points = new List<Vec3>();
            var cells = new Dictionary<(long, long, long), List<int>>();
            var edges = new Dictionary<(int, int), (int Used, int From, int To)>();
            foreach (Triangle t in triangles)
            {
                int[] ids = t.Points.Select(p => Find(p, points, cells)).ToArray();
                if (ids.Distinct().Count() < 3)
                {
                    // 点をまとめると、つぶれる。
                    continue;
                }

                for (int i = 0; i < 3; i++)
                {
                    int a = ids[i];
                    int b = ids[(i + 1) % 3];
                    var edge = (Math.Min(a, b), Math.Max(a, b));
                    edges[edge] = (edges.TryGetValue(edge, out var known) ? known.Used + 1 : 1, a, b);
                }
            }

            return edges.Values.Where(edge => edge.Used == 1 && edge.From != edge.To)
                .Select(edge => (points[edge.From], points[edge.To])).ToArray();
        }

        public static IEnumerable<Triangle> Triangles(RoadMesh mesh)
        {
            foreach (RoadMeshPart part in mesh.Chunks.SelectMany(c => c.Parts))
            {
                for (int i = 0; i < part.Indices.Length; i += 3)
                {
                    int[] ids = { part.Indices[i], part.Indices[i + 1], part.Indices[i + 2] };
                    yield return new Triangle(
                        part.Surface,
                        ids.Select(id => Read(part.Positions, id)).ToArray(),
                        ids.Select(id => Read(part.Normals, id)).ToArray());
                }
            }
        }

        private static Vec3 Read(float[] values, int id) =>
            new Vec3(values[id * 3], values[id * 3 + 1], values[id * 3 + 2]);

        private static int Find(Vec3 p, List<Vec3> points, Dictionary<(long, long, long), List<int>> cells)
        {
            long x = (long)Math.Floor(p.X / Weld);
            long y = (long)Math.Floor(p.Y / Weld);
            long z = (long)Math.Floor(p.Z / Weld);
            for (long i = x - 1; i <= x + 1; i++)
            {
                for (long j = y - 1; j <= y + 1; j++)
                {
                    for (long k = z - 1; k <= z + 1; k++)
                    {
                        if (!cells.TryGetValue((i, j, k), out List<int> near))
                        {
                            continue;
                        }

                        foreach (int id in near)
                        {
                            Vec3 q = points[id];
                            if ((p - q).Length < Weld)
                            {
                                return id;
                            }
                        }
                    }
                }
            }

            points.Add(p);
            if (!cells.ContainsKey((x, y, z)))
            {
                cells[(x, y, z)] = new List<int>();
            }

            cells[(x, y, z)].Add(points.Count - 1);
            return points.Count - 1;
        }

        public sealed class Triangle
        {
            public Triangle(SurfaceKind surface, Vec3[] points, Vec3[] vertexNormals)
            {
                Surface = surface;
                Points = points;
                VertexNormals = vertexNormals;
                Normal = Vec3.Cross(points[1] - points[0], points[2] - points[0]);
            }

            public SurfaceKind Surface { get; }

            public Vec3[] Points { get; }

            public Vec3[] VertexNormals { get; }

            public double LongestEdge => Math.Max(
                (Points[1] - Points[0]).Length,
                Math.Max((Points[2] - Points[1]).Length, (Points[0] - Points[2]).Length));

            /// <summary>(b−a)×(c−a)。長さは面積の2倍。</summary>
            public Vec3 Normal { get; }
        }
    }
}
