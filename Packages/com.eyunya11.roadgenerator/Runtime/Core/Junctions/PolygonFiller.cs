using System;
using System.Collections.Generic;
using System.Linq;

namespace RoadGenerator.Core
{
    /// <summary>上から見た多角形を、三角形に分ける。</summary>
    public static class PolygonFiller
    {
        private const double Flat = 1e-9;
        private const double NearEdge = 0.3;
        private const int MostFlips = 50;

        /// <param name="outline">一直線に並ぶ点も、すべて三角形の頂点になる。</param>
        /// <param name="inner">面の中に足す点。外周の外か、すぐそばのものは使わない。</param>
        /// <param name="triangles">点の番号を3つずつ。表が上を向く。inner の番号は、outline の続き。</param>
        /// <returns>外周が自分と交わるなど、分けられなければ false。</returns>
        public static bool TryFill(
            IReadOnlyList<Vec3> outline, IReadOnlyList<Vec3> inner, out List<int> triangles)
        {
            Vec2[] points = outline.Concat(inner).Select(point => point.Plan).ToArray();
            triangles = new List<int>();
            List<int> ring = Enumerable.Range(0, outline.Count).ToList();
            double area = Area(points.Take(outline.Count).ToArray());
            if (outline.Count < 3 || Math.Abs(area) < Flat)
            {
                return false;
            }

            // 表が上を向くのは、上から見て時計回りのとき。
            if (area > 0)
            {
                ring.Reverse();
            }

            var faces = new List<int[]>();
            while (ring.Count > 3)
            {
                int ear = FindEar(points, ring);
                if (ear < 0)
                {
                    return false;
                }

                faces.Add(CornerAt(ring, ear));
                ring.RemoveAt(ear);
            }

            faces.Add(ring.ToArray());
            if (faces.Any(face => Turn(points, face[0], face[1], face[2]) <= Flat))
            {
                return false;
            }

            for (int i = outline.Count; i < points.Length; i++)
            {
                Insert(points, outline.Count, faces, i);
            }

            Flip(points, faces);
            triangles.AddRange(faces.SelectMany(face => face));
            return true;
        }

        /// <summary>上から見た面積。時計回りなら負。</summary>
        internal static double Area(IReadOnlyList<Vec2> outline)
        {
            double area = 0;
            for (int i = 2; i < outline.Count; i++)
            {
                area += Vec2.Cross(outline[i - 1] - outline[0], outline[i] - outline[0]) / 2;
            }

            return area;
        }

        /// <summary>点が、上から見て外周の内側にあるか。</summary>
        internal static bool Contains(IReadOnlyList<Vec2> outline, Vec2 point)
        {
            bool isInside = false;
            for (int i = 0; i < outline.Count; i++)
            {
                Vec2 a = outline[i];
                Vec2 b = outline[(i + 1) % outline.Count];
                if (a.Z > point.Z != b.Z > point.Z
                    && point.X < a.X + (b.X - a.X) * (point.Z - a.Z) / (b.Z - a.Z))
                {
                    isInside = !isInside;
                }
            }

            return isInside;
        }

        /// <summary>切り取れる角のうち、いちばん細長くならないもの。</summary>
        private static int FindEar(Vec2[] points, List<int> ring)
        {
            int best = -1;
            double bestShape = 0;
            for (int i = 0; i < ring.Count; i++)
            {
                int before = ring[(i + ring.Count - 1) % ring.Count];
                int after = ring[(i + 1) % ring.Count];
                double turn = Turn(points, before, ring[i], after);
                double across = (points[after] - points[before]).Length;
                double shape = turn / (across * across + Flat);
                if (turn > Flat && shape > bestShape && IsEmpty(points, ring, before, ring[i], after))
                {
                    best = i;
                    bestShape = shape;
                }
            }

            return best;
        }

        /// <summary>角を切り取る三角形の中に、ほかの点がないか。</summary>
        private static bool IsEmpty(Vec2[] points, List<int> ring, int a, int b, int c)
        {
            foreach (int index in ring)
            {
                if (index != a && index != b && index != c && Holds(points, a, b, c, index, -Flat))
                {
                    return false;
                }
            }

            return true;
        }

        private static int[] CornerAt(List<int> ring, int index) => new[]
        {
            ring[(index + ring.Count - 1) % ring.Count], ring[index], ring[(index + 1) % ring.Count],
        };

        /// <summary>a から b、c と進むとき、右へ曲がるほど大きい。三角形の面積の2倍。</summary>
        private static double Turn(Vec2[] points, int a, int b, int c) =>
            -Vec2.Cross(points[b] - points[a], points[c] - points[a]);

        private static bool Holds(Vec2[] points, int a, int b, int c, int point, double margin) =>
            Turn(points, a, b, point) >= margin && Turn(points, b, c, point) >= margin
            && Turn(points, c, a, point) >= margin;

        private static void Insert(Vec2[] points, int outlineCount, List<int[]> faces, int point)
        {
            for (int i = 0; i < outlineCount; i++)
            {
                if (DistanceTo(points[i], points[(i + 1) % outlineCount], points[point]) < NearEdge)
                {
                    return;
                }
            }

            int index = faces.FindIndex(face => Holds(points, face[0], face[1], face[2], point, Flat));
            if (index >= 0)
            {
                int[] face = faces[index];
                faces.RemoveAt(index);
                faces.Add(new[] { face[0], face[1], point });
                faces.Add(new[] { face[1], face[2], point });
                faces.Add(new[] { face[2], face[0], point });
            }
        }

        private static double DistanceTo(Vec2 from, Vec2 to, Vec2 point)
        {
            Vec2 line = to - from;
            double square = Vec2.Dot(line, line);
            double along = square > 0 ? Math.Max(0, Math.Min(1, Vec2.Dot(point - from, line) / square)) : 0;
            return (from + line * along - point).Length;
        }

        /// <summary>隣り合う2つの三角形の境目を入れ替えて、細長い三角形を減らす。</summary>
        private static void Flip(Vec2[] points, List<int[]> faces)
        {
            bool isChanged = true;
            for (int step = 0; step < MostFlips && isChanged; step++)
            {
                isChanged = false;
                var owners = new Dictionary<(int, int), int>();
                for (int i = 0; i < faces.Count; i++)
                {
                    for (int k = 0; k < 3; k++)
                    {
                        owners[(faces[i][k], faces[i][(k + 1) % 3])] = i;
                    }
                }

                var used = new HashSet<int>();
                for (int i = 0; i < faces.Count; i++)
                {
                    for (int k = 0; k < 3 && !used.Contains(i); k++)
                    {
                        int from = faces[i][k];
                        int to = faces[i][(k + 1) % 3];
                        int first = faces[i][(k + 2) % 3];
                        if (!owners.TryGetValue((to, from), out int other) || other < i || used.Contains(other))
                        {
                            continue;
                        }

                        int second = faces[other].First(index => index != from && index != to);
                        if (Turn(points, first, from, second) > Flat && Turn(points, second, to, first) > Flat
                            && AngleAt(points, from, first, to) + AngleAt(points, to, second, from) > Math.PI + Flat)
                        {
                            faces[i] = new[] { first, from, second };
                            faces[other] = new[] { second, to, first };
                            used.Add(i);
                            used.Add(other);
                            isChanged = true;
                        }
                    }
                }
            }
        }

        private static double AngleAt(Vec2[] points, int from, int corner, int to)
        {
            Vec2 a = points[from] - points[corner];
            Vec2 b = points[to] - points[corner];
            return Math.Abs(Math.Atan2(Vec2.Cross(a, b), Vec2.Dot(a, b)));
        }
    }
}
