using System;
using System.Collections.Generic;
using System.Linq;

namespace RoadGenerator.Core
{
    /// <summary>道路の1区切り分の面を張る。</summary>
    internal sealed class RoadMeshChunkBuilder
    {
        /// <summary>破線の1本の長さと、間隔の長さ。</summary>
        internal const double DashLength = 5;

        private const double Tolerance = 1e-9;
        private const int NoSurface = -1;

        private readonly RoadMeshPartBuilder[] _parts =
            Enum.GetValues(typeof(SurfaceKind)).Cast<SurfaceKind>().Select(s => new RoadMeshPartBuilder(s)).ToArray();

        // 直前に張った面の、終わり側の頂点。続きの面で使い回す。
        private int[] _lastSurfaces = Array.Empty<int>();
        private int[] _lastVertices = Array.Empty<int>();

        private readonly bool _isPlanar;

        /// <param name="isPlanar">路面と歩道の模様を、道路に沿わせずに、上から見た位置で決めるか。</param>
        public RoadMeshChunkBuilder(bool isPlanar = false)
        {
            _isPlanar = isPlanar;
        }

        /// <summary>張り終えた路面に、線を切り込む。</summary>
        /// <param name="chunks">道路に沿った順。線は、区切りをまたいでもよい。</param>
        /// <param name="marks">位置は、メッシュの原点から測る。</param>
        public static void AddMarks(IReadOnlyList<RoadMeshChunkBuilder> chunks, IReadOnlyList<RoadMark> marks)
        {
            if (marks.Count > 0)
            {
                new MarkCutter(chunks.Select(chunk => chunk._parts).ToArray()).Cut(marks);
            }
        }

        /// <summary>次の面を、直前の面とは別の頂点で張り始める。</summary>
        public void Break()
        {
            _lastSurfaces = Array.Empty<int>();
        }

        /// <summary>2つの断面の間に面を張る。</summary>
        public void AddSpan(RoadFrame from, StripProfile fromProfile, RoadFrame to, StripProfile toProfile)
        {
            int count = fromProfile.Strips.Count;
            if (_lastSurfaces.Length != count)
            {
                _lastSurfaces = Enumerable.Repeat(NoSurface, count).ToArray();
                _lastVertices = new int[count * 2];
            }

            bool isGap = (from.Distance + to.Distance) / 2 % (DashLength * 2) >= DashLength;
            for (int i = 0; i < count; i++)
            {
                SectionStrip start = fromProfile.Strips[i];
                SectionStrip end = toProfile.Strips[i];
                SurfaceKind surface = start.IsDashed && isGap ? SurfaceKind.Asphalt : start.Surface;
                RoadMeshPartBuilder part = _parts[(int)surface];
                if (_lastSurfaces[i] != (int)surface)
                {
                    AddVertices(part, from, start, i);
                }

                int startLeft = _lastVertices[i * 2];
                int startRight = _lastVertices[i * 2 + 1];
                AddVertices(part, to, end, i);
                int endLeft = _lastVertices[i * 2];
                int endRight = _lastVertices[i * 2 + 1];
                part.AddTriangle(startLeft, endRight, startRight);
                part.AddTriangle(startLeft, endLeft, endRight);
                _lastSurfaces[i] = (int)surface;
            }
        }

        /// <summary>断面の切り口をふさぐ。</summary>
        /// <param name="isForward">進む向きを表にするか。</param>
        public void AddCap(RoadFrame frame, StripProfile profile, bool isForward)
        {
            RoadMeshPartBuilder part = _parts[(int)SurfaceKind.Side];
            double sign = isForward ? 1 : -1;
            var normal = new Vec3(frame.Direction * sign, 0);
            double left = profile.LeftOffset;
            double width = left - profile.RightOffset;
            foreach (SectionStrip strip in profile.Strips)
            {
                if (strip.LeftOffset - strip.RightOffset <= Tolerance)
                {
                    continue;
                }

                var outline = new List<(double Offset, double Height)>();
                AddSide(outline, profile, strip.LeftOffset, Bottom(strip.LeftOffset), strip.LeftHeight);
                int leftCount = outline.Count;
                AddSide(outline, profile, strip.RightOffset, Bottom(strip.RightOffset), strip.RightHeight);
                outline.Reverse(leftCount, outline.Count - leftCount);

                int center = AddCapVertex(outline.Average(p => p.Offset), outline.Average(p => p.Height));
                int[] ring = outline.Select(p => AddCapVertex(p.Offset, p.Height)).ToArray();
                for (int i = 0; i < ring.Length; i++)
                {
                    int next = ring[(i + 1) % ring.Length];
                    if (isForward)
                    {
                        part.AddTriangle(center, next, ring[i]);
                    }
                    else
                    {
                        part.AddTriangle(center, ring[i], next);
                    }
                }
            }

            double Bottom(double offset) =>
                profile.LeftBottom + (profile.RightBottom - profile.LeftBottom) * (left - offset) / width;

            int AddCapVertex(double offset, double height) =>
                part.AddVertex(frame.At(offset, height), normal, offset, height);
        }

        /// <summary>三角形に分けた路面を足す。向きは頂点でならす。</summary>
        public void AddRoadSurface(IReadOnlyList<Vec3> points, IReadOnlyList<int> triangles)
        {
            var normals = new Vec3[points.Count];
            for (int i = 0; i < triangles.Count; i += 3)
            {
                Vec3 a = points[triangles[i]];
                Vec3 normal = Vec3.Cross(points[triangles[i + 1]] - a, points[triangles[i + 2]] - a);
                for (int k = 0; k < 3; k++)
                {
                    normals[triangles[i + k]] += normal;
                }
            }

            RoadMeshPartBuilder part = _parts[(int)SurfaceKind.Asphalt];
            int[] ids = points.Select((point, i) =>
            {
                double length = normals[i].Length;
                Vec3 normal = length > 0 ? normals[i] * (1 / length) : new Vec3(0, 1, 0);
                return part.AddVertex(point, normal, point.X, point.Z);
            }).ToArray();
            for (int i = 0; i < triangles.Count; i += 3)
            {
                part.AddTriangle(ids[triangles[i]], ids[triangles[i + 1]], ids[triangles[i + 2]]);
            }
        }

        public IReadOnlyList<RoadMeshPart> Build() =>
            _parts.Select(part => part.Build()).Where(part => part != null).ToArray();

        /// <summary>切り口の縦の辺を、下から上へ足す。同じ位置にある段差の角も、点として入れる。</summary>
        private static void AddSide(
            List<(double Offset, double Height)> outline, StripProfile profile,
            double offset, double bottom, double top)
        {
            var heights = new List<double> { bottom, top };
            foreach (SectionStrip strip in profile.Strips)
            {
                AddHeight(strip.LeftOffset, strip.LeftHeight);
                AddHeight(strip.RightOffset, strip.RightHeight);
            }

            heights.Sort();
            outline.AddRange(heights.Select(height => (offset, height)));

            void AddHeight(double stripOffset, double height)
            {
                if (Math.Abs(stripOffset - offset) <= Tolerance && height > bottom + Tolerance
                    && height < top - Tolerance && !heights.Any(h => Math.Abs(h - height) <= Tolerance))
                {
                    heights.Add(height);
                }
            }
        }

        private void AddVertices(RoadMeshPartBuilder part, RoadFrame frame, SectionStrip strip, int index)
        {
            Vec3 normal = frame.Normal(strip.LeftOffset, strip.LeftHeight, strip.RightOffset, strip.RightHeight);

            // 縦の面では、横の座標に高さの差を足す。模様が伸びないようにするため。
            bool isUpright = strip.LeftOffset - strip.RightOffset <= Tolerance;
            double rightU = isUpright
                ? strip.LeftOffset - Math.Abs(strip.LeftHeight - strip.RightHeight)
                : strip.RightOffset;
            _lastVertices[index * 2] = Add(frame.At(strip.LeftOffset, strip.LeftHeight), strip.LeftOffset);
            _lastVertices[index * 2 + 1] = Add(frame.At(strip.RightOffset, strip.RightHeight), rightU);

            int Add(Vec3 position, double u) =>
                _isPlanar && (strip.Surface == SurfaceKind.Asphalt || strip.Surface == SurfaceKind.Sidewalk)
                    ? part.AddVertex(position, normal, position.X, position.Z)
                    : part.AddVertex(position, normal, u, frame.Distance);
        }
    }
}
