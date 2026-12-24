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

        /// <summary>次の面を、直前の面とは別の頂点で張り始める。</summary>
        public void Break()
        {
            _lastSurfaces = Array.Empty<int>();
        }

        /// <summary>2つの断面の間に面を張る。</summary>
        public void AddSpan(RoadFrame from, SectionProfile fromProfile, RoadFrame to, SectionProfile toProfile)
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
        public void AddCap(RoadFrame frame, SectionProfile profile, bool isForward)
        {
            RoadMeshPartBuilder part = _parts[(int)SurfaceKind.Side];
            double sign = isForward ? 1 : -1;
            var normal = new Vec3(frame.Direction * sign, 0);
            double left = profile.Layout.LeftWidth;
            double width = left + profile.Layout.RightWidth;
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

        public IReadOnlyList<RoadMeshPart> Build() =>
            _parts.Select(part => part.Build()).Where(part => part != null).ToArray();

        /// <summary>切り口の縦の辺を、下から上へ足す。同じ位置にある段差の角も、点として入れる。</summary>
        private static void AddSide(
            List<(double Offset, double Height)> outline, SectionProfile profile,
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
            _lastVertices[index * 2] = part.AddVertex(
                frame.At(strip.LeftOffset, strip.LeftHeight), normal, strip.LeftOffset, frame.Distance);
            _lastVertices[index * 2 + 1] = part.AddVertex(
                frame.At(strip.RightOffset, strip.RightHeight), normal, rightU, frame.Distance);
        }
    }
}
