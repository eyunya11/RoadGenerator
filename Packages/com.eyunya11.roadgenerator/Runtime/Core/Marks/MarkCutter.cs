using System;
using System.Collections.Generic;
using System.Linq;

namespace RoadGenerator.Core
{
    /// <summary>
    /// 張り終えた路面に、線の形を切り込む。切った辺に増えた点は、隣の面の辺にも入れるので、すき間ができない。
    /// </summary>
    internal sealed class MarkCutter
    {
        /// <summary>線の辺の上にあるとみなす離れ（m）。</summary>
        private const double OnLine = 1e-5;

        /// <summary>これより短い辺の向きは、当てにしない（m）。</summary>
        private const double ShortestEdge = 1e-6;

        private const double SmallestArea = 1e-9;

        // 四角の辺。道路を横切る辺から先に切る。
        private static readonly (int From, int To)[] SideOrder = { (0, 1), (2, 3), (1, 2), (3, 0) };

        private readonly IReadOnlyList<IReadOnlyList<RoadMeshPartBuilder>> _chunks;
        private readonly PointWelder _welder = new PointWelder();
        private readonly List<Face> _faces = new List<Face>();

        // 辺の始まりと終わりの点の番号から、面を引く。
        private readonly Dictionary<long, Face> _owners = new Dictionary<long, Face>();

        /// <param name="chunks">道路に沿った順の、区切りごとの面。面の種類の番号で並べる。</param>
        public MarkCutter(IReadOnlyList<IReadOnlyList<RoadMeshPartBuilder>> chunks)
        {
            _chunks = chunks;
        }

        /// <summary>線の内側の路面を、線の種類の面に移す。先の線は、後の線で塗り替えない。</summary>
        public void Cut(IReadOnlyList<RoadMark> marks)
        {
            PlanBox[] boxes = marks.Select(mark => new PlanBox(mark.Corners)).ToArray();
            if (!Collect(boxes))
            {
                return;
            }

            for (int i = 0; i < marks.Count; i++)
            {
                Paint(marks[i], boxes[i]);
            }

            Rewrite();
        }

        /// <summary>線のそばの路面と、その辺に接する面を集める。</summary>
        /// <returns>切る相手がなければ false。</returns>
        private bool Collect(PlanBox[] boxes)
        {
            var isNear = new bool[_chunks.Count];
            for (int i = 0; i < _chunks.Count; i++)
            {
                RoadMeshPartBuilder road = _chunks[i][(int)SurfaceKind.Asphalt];
                for (int triangle = 0; triangle < road.TriangleCount; triangle++)
                {
                    (int a, int b, int c) = road.TriangleAt(triangle);
                    var box = new PlanBox(road.PointAt(a).Plan, road.PointAt(b).Plan, road.PointAt(c).Plan);
                    if (Array.Exists(boxes, other => other.Overlaps(box)))
                    {
                        isNear[i] = true;
                        _welder.Add(road.PointAt(a));
                        _welder.Add(road.PointAt(b));
                        _welder.Add(road.PointAt(c));
                    }
                }
            }

            // 区切りの境目の辺は、隣の区切りの面も使う。
            int count = _welder.Count;
            for (int i = 0; i < _chunks.Count && count > 0; i++)
            {
                if (isNear[i] || (i > 0 && isNear[i - 1]) || (i + 1 < _chunks.Count && isNear[i + 1]))
                {
                    foreach (RoadMeshPartBuilder part in _chunks[i])
                    {
                        AddFaces(part, _chunks[i], count);
                    }
                }
            }

            return count > 0;
        }

        /// <param name="count">切るかもしれない路面の、点の数。</param>
        private void AddFaces(RoadMeshPartBuilder part, IReadOnlyList<RoadMeshPartBuilder> chunk, int count)
        {
            int[] points = Enumerable.Range(0, part.VertexCount).Select(i => _welder.Find(part.PointAt(i), count)).ToArray();
            for (int triangle = 0; triangle < part.TriangleCount; triangle++)
            {
                (int a, int b, int c) = part.TriangleAt(triangle);
                int known = (points[a] >= 0 ? 1 : 0) + (points[b] >= 0 ? 1 : 0) + (points[c] >= 0 ? 1 : 0);
                if (known >= 2)
                {
                    var face = new Face(part, chunk, triangle, new List<Corner> { CornerOf(a), CornerOf(b), CornerOf(c) });
                    _faces.Add(face);
                    Own(face);
                }
            }

            Corner CornerOf(int vertex) =>
                CreateCorner(vertex, points[vertex] >= 0 ? points[vertex] : _welder.Add(part.PointAt(vertex)));
        }

        private Corner CreateCorner(int vertex, int point) => new Corner(vertex, point, _welder.PointAt(point).Plan);

        private void Own(Face face)
        {
            for (int i = 0; i < face.Loop.Count; i++)
            {
                _owners[KeyOf(face.Loop[i].Point, face.Loop[(i + 1) % face.Loop.Count].Point)] = face;
            }
        }

        /// <summary>2つの番号を、重ならない1つの数にする。辞書の中で散らばるように、素数を掛ける。</summary>
        private static long KeyOf(int from, int to) => from * 2654435761L + to;

        private void Paint(RoadMark mark, PlanBox box)
        {
            Side[] sides = SidesOf(mark);
            if (sides == null)
            {
                return;
            }

            int count = _faces.Count;
            for (int i = 0; i < count; i++)
            {
                Face face = _faces[i];
                if (face.IsRoad && box.Overlaps(face.Box) && Overlaps(face, mark, sides))
                {
                    foreach (Side side in sides)
                    {
                        if (!KeepInside(face, side))
                        {
                            face = null;
                            break;
                        }
                    }

                    face?.PaintWith(mark.Surface);
                }
            }
        }

        /// <returns>四角がつぶれていれば null。</returns>
        private static Side[] SidesOf(RoadMark mark)
        {
            Vec2 middle = (mark.Corners[0] + mark.Corners[1] + mark.Corners[2] + mark.Corners[3]) * 0.25;
            var sides = new Side[SideOrder.Length];
            for (int i = 0; i < sides.Length; i++)
            {
                Vec2 from = mark.Corners[SideOrder[i].From];
                Vec2 inward = (mark.Corners[SideOrder[i].To] - from).Normalized().Left();
                double distance = Vec2.Dot(inward, middle - from);
                if (Math.Abs(distance) <= OnLine)
                {
                    return null;
                }

                sides[i] = new Side(from, distance < 0 ? inward * -1 : inward);
            }

            return sides;
        }

        /// <summary>面と四角が、線に触れるだけでなく重なるか。</summary>
        private static bool Overlaps(Face face, RoadMark mark, Side[] sides)
        {
            List<Corner> loop = face.Loop;
            foreach (Side side in sides)
            {
                if (FarthestInside(loop, side) <= OnLine)
                {
                    return false;
                }
            }

            for (int i = 0; i < loop.Count; i++)
            {
                Vec2 from = loop[i].Plan;
                Vec2 edge = loop[(i + 1) % loop.Count].Plan - from;
                double length = edge.Length;

                // 上を向いた面は時計回りなので、右が内側。
                double farthest = double.NegativeInfinity;
                for (int k = 0; k < mark.Corners.Count; k++)
                {
                    farthest = Math.Max(farthest, -Vec2.Cross(edge, mark.Corners[k] - from));
                }

                if (length > ShortestEdge && farthest <= OnLine * length)
                {
                    return false;
                }
            }

            return true;
        }

        private static double FarthestInside(List<Corner> loop, Side side)
        {
            double farthest = double.NegativeInfinity;
            foreach (Corner corner in loop)
            {
                farthest = Math.Max(farthest, side.DistanceOf(corner.Plan));
            }

            return farthest;
        }

        private static double FarthestOutside(List<Corner> loop, Side side)
        {
            double farthest = double.NegativeInfinity;
            foreach (Corner corner in loop)
            {
                farthest = Math.Max(farthest, -side.DistanceOf(corner.Plan));
            }

            return farthest;
        }

        /// <summary>面を辺の線で分け、外側を別の面にする。</summary>
        /// <returns>内側が残らなければ false。</returns>
        private bool KeepInside(Face face, Side side)
        {
            List<Corner> loop = face.Loop;
            if (FarthestInside(loop, side) <= OnLine)
            {
                return false;
            }

            if (FarthestOutside(loop, side) <= OnLine)
            {
                return true;
            }

            for (int i = 0; i < loop.Count; i++)
            {
                double from = side.DistanceOf(loop[i].Plan);
                double to = side.DistanceOf(loop[(i + 1) % loop.Count].Plan);
                if ((from > OnLine && to < -OnLine) || (from < -OnLine && to > OnLine))
                {
                    SplitEdge(face, i, from / (from - to));
                    i++;
                }
            }

            List<Corner> inside = loop.FindAll(corner => side.DistanceOf(corner.Plan) >= -OnLine);
            List<Corner> outside = loop.FindAll(corner => side.DistanceOf(corner.Plan) <= OnLine);
            if (inside.Count < 3)
            {
                return false;
            }

            face.Loop = inside;
            face.IsChanged = true;
            Own(face);
            if (outside.Count >= 3)
            {
                var rest = new Face(face, outside);
                _faces.Add(rest);
                Own(rest);
            }

            return true;
        }

        /// <summary>辺の途中に点を足す。隣の面の、同じ辺にも足す。</summary>
        private void SplitEdge(Face face, int index, double along)
        {
            Corner from = face.Loop[index];
            Corner to = face.Loop[(index + 1) % face.Loop.Count];
            Vec3 start = _welder.PointAt(from.Point);
            Vec3 position = start + (_welder.PointAt(to.Point) - start) * along;
            int point = _welder.AddNew(position);
            int vertex = face.Part.AddBetween(from.Vertex, to.Vertex, along, position);
            Insert(face, index, CreateCorner(vertex, point));

            if (_owners.TryGetValue(KeyOf(to.Point, from.Point), out Face other))
            {
                int place = other.Loop.FindIndex(corner => corner.Point == to.Point);
                Corner far = other.Loop[place];
                Corner near = other.Loop[(place + 1) % other.Loop.Count];
                if (other.Part != face.Part || far.Vertex != to.Vertex || near.Vertex != from.Vertex)
                {
                    vertex = other.Part.AddBetween(near.Vertex, far.Vertex, along, position);
                }

                Insert(other, place, CreateCorner(vertex, point));
            }
        }

        private void Insert(Face face, int index, Corner corner)
        {
            int before = face.Loop[index].Point;
            int after = face.Loop[(index + 1) % face.Loop.Count].Point;
            face.Loop.Insert(index + 1, corner);
            face.IsChanged = true;
            _owners.Remove(KeyOf(before, after));
            _owners[KeyOf(before, corner.Point)] = face;
            _owners[KeyOf(corner.Point, after)] = face;
        }

        /// <summary>変わった面だけを、張り直す。</summary>
        private void Rewrite()
        {
            foreach (IGrouping<RoadMeshPartBuilder, Face> group in
                _faces.Where(face => face.IsChanged && face.Triangle >= 0).GroupBy(face => face.Part))
            {
                group.Key.RemoveTriangles(group.Select(face => face.Triangle));
            }

            var copies = new Dictionary<(RoadMeshPartBuilder Part, RoadMeshPartBuilder Target, int Vertex), int>();
            foreach (Face face in _faces.Where(face => face.IsChanged))
            {
                RoadMeshPartBuilder target = face.Chunk[(int)face.Surface];
                int[] vertices = face.Loop.Select(corner => VertexIn(face, target, corner.Vertex)).ToArray();
                AddTriangles(target, new List<int>(vertices));
            }

            int VertexIn(Face face, RoadMeshPartBuilder target, int vertex)
            {
                if (target == face.Part)
                {
                    return vertex;
                }

                if (!copies.TryGetValue((face.Part, target, vertex), out int copy))
                {
                    copy = target.CopyVertex(face.Part, vertex);
                    copies[(face.Part, target, vertex)] = copy;
                }

                return copy;
            }
        }

        /// <summary>凸の面を、細長い三角形ができにくい頂点から順に切り取る。</summary>
        private static void AddTriangles(RoadMeshPartBuilder part, List<int> loop)
        {
            Vec3 origin = part.PointAt(loop[0]);
            var normal = new Vec3(0, 0, 0);
            for (int i = 1; i + 1 < loop.Count; i++)
            {
                normal += Vec3.Cross(part.PointAt(loop[i]) - origin, part.PointAt(loop[i + 1]) - origin);
            }

            double rest = normal.Length;
            normal *= rest > 0 ? 1 / rest : 0;
            while (loop.Count > 3)
            {
                int best = -1;
                double bestShape = 0;
                double bestArea = 0;
                for (int i = 0; i < loop.Count; i++)
                {
                    Vec3 before = part.PointAt(loop[(i + loop.Count - 1) % loop.Count]);
                    Vec3 tip = part.PointAt(loop[i]);
                    Vec3 after = part.PointAt(loop[(i + 1) % loop.Count]);
                    double area = Vec3.Dot(Vec3.Cross(tip - before, after - before), normal);
                    double longest = Math.Max(
                        (tip - before).Length, Math.Max((after - tip).Length, (after - before).Length));
                    double shape = area / (longest * longest);

                    // 残りがつぶれると、一直線に並んだ点が、どの三角形の角にもならない。
                    if (shape > bestShape && rest - area > SmallestArea)
                    {
                        (best, bestShape, bestArea) = (i, shape, area);
                    }
                }

                if (best < 0)
                {
                    return;
                }

                part.AddTriangle(
                    loop[(best + loop.Count - 1) % loop.Count], loop[best], loop[(best + 1) % loop.Count]);
                loop.RemoveAt(best);
                rest -= bestArea;
            }

            part.AddTriangle(loop[0], loop[1], loop[2]);
        }

        /// <summary>四角の1つの辺の線。</summary>
        private readonly struct Side
        {
            private readonly Vec2 _from;
            private readonly Vec2 _inward;

            public Side(Vec2 from, Vec2 inward)
            {
                _from = from;
                _inward = inward;
            }

            /// <summary>線からの離れ。内側なら正。</summary>
            public double DistanceOf(Vec2 point) => Vec2.Dot(_inward, point - _from);
        }

        /// <summary>面の角。</summary>
        private readonly struct Corner
        {
            /// <param name="vertex">面の種類の中での、頂点の番号。</param>
            /// <param name="point">同じ場所の頂点をまとめた、点の番号。</param>
            public Corner(int vertex, int point, Vec2 plan)
            {
                Vertex = vertex;
                Point = point;
                Plan = plan;
            }

            public int Vertex { get; }

            public int Point { get; }

            /// <summary>上から見た位置。</summary>
            public Vec2 Plan { get; }
        }

        /// <summary>切る途中の、凸の面。</summary>
        private sealed class Face
        {
            /// <param name="triangle">元の三角形の番号。</param>
            public Face(
                RoadMeshPartBuilder part, IReadOnlyList<RoadMeshPartBuilder> chunk, int triangle, List<Corner> loop)
            {
                Part = part;
                Chunk = chunk;
                Triangle = triangle;
                Loop = loop;
                Surface = part.Surface;
                Box = new PlanBox(loop.Select(corner => part.PointAt(corner.Vertex).Plan));
            }

            /// <summary>面を分けたときの、残り。</summary>
            public Face(Face source, List<Corner> loop)
                : this(source.Part, source.Chunk, -1, loop)
            {
                IsChanged = true;
            }

            /// <summary>頂点がある所。</summary>
            public RoadMeshPartBuilder Part { get; }

            public IReadOnlyList<RoadMeshPartBuilder> Chunk { get; }

            public int Triangle { get; }

            /// <summary>まわりの角。元の三角形と同じ向きに回る。</summary>
            public List<Corner> Loop { get; set; }

            /// <summary>元の面を囲む箱。小さくなっても変えない。</summary>
            public PlanBox Box { get; }

            public SurfaceKind Surface { get; private set; }

            public bool IsChanged { get; set; }

            public bool IsRoad => Surface == SurfaceKind.Asphalt;

            public void PaintWith(SurfaceKind surface)
            {
                Surface = surface;
                IsChanged = true;
            }
        }
    }
}
