using System;
using System.Collections.Generic;
using System.Linq;

namespace RoadGenerator.Core
{
    /// <summary>
    /// 縁で囲まれた車道の面。主の道路の車道を元の形のまま通し、残りをふさぐ。うまくいかなければ、全体を1つの面にする。
    /// </summary>
    internal sealed class JunctionSurface
    {
        private const double SamePlace = 1e-4;
        private const double SteepestSlope = 0.15;
        private const double AreaError = 1e-3;
        private const double SmallestArea = 1e-3;
        private const double StraightEnough = Math.PI / 6;

        private readonly JunctionOutline _outline;
        private readonly JunctionParts _parts;
        private readonly IReadOnlyList<Vec3> _places;
        private readonly List<Vec3> _points = new List<Vec3>();
        private readonly List<Row> _rows = new List<Row>();
        private readonly List<(Vec3[] Points, List<int> Triangles)> _fills = new List<(Vec3[], List<int>)>();
        private readonly List<(JunctionStretch Stretch, int Index, bool IsForward)> _medianEnds =
            new List<(JunctionStretch, int, bool)>();

        private readonly bool _keepsMedian;
        private readonly bool _hasMain;

        /// <param name="parts">縁まで作り終えたもの。</param>
        /// <param name="places">交差点に含まれる場所。</param>
        public JunctionSurface(JunctionParts parts, IReadOnlyList<Vec3> places)
        {
            JunctionOutline outline = parts.Outline;
            IReadOnlyList<JunctionEdge> edges = parts.Edges;
            _outline = outline;
            _parts = parts;
            _places = places;
            for (int i = 0; i < edges.Count; i++)
            {
                foreach (Vec3 point in edges[i].Points.Concat(AcrossMouth(outline.Sides[i].End)))
                {
                    AddPoint(point);
                }
            }

            while (_points.Count > 1 && IsSame(_points[0], _points[_points.Count - 1]))
            {
                _points.RemoveAt(_points.Count - 1);
            }

            double area = Math.Abs(PolygonFiller.Area(_points.Select(point => point.Plan).ToArray()));
            _keepsMedian = outline.Equipment.Control != JunctionControl.Signal;
            _hasMain = AddMain(ref _keepsMedian) && FillBesideMain(area);
            if (!_hasMain)
            {
                _keepsMedian = false;
                _medianEnds.Clear();
                Curve = null;
                _fills.Clear();
                AddFill(_points, true);
            }
        }

        /// <summary>端どうしがつながる主の道路の、間の曲線。曲線で通していなければ null。</summary>
        public JunctionMainCurve Curve { get; private set; }

        public void AddTo(RoadMeshChunkBuilder chunk)
        {
            if (_hasMain)
            {
                AddRows(chunk);
            }

            foreach ((Vec3[] points, List<int> triangles) in _fills)
            {
                chunk.AddRoadSurface(points, triangles);
            }

            foreach (JunctionArm mouth in _outline.Mouths)
            {
                bool isKept = _keepsMedian && (mouth == _outline.Main?.First || mouth == _outline.Main?.Second);
                JunctionStretch stretch = _parts.StretchOf(mouth);
                int index = IndexOf(stretch, mouth);
                StripProfile median = isKept ? null : stretch.MedianAt(index);
                if (median != null)
                {
                    chunk.AddCap(stretch.FrameAt(index), median, mouth.Sign < 0);
                }
            }

            foreach ((JunctionStretch stretch, int index, bool isForward) in _medianEnds)
            {
                StripProfile median = stretch.MedianAt(index);
                if (median != null)
                {
                    chunk.AddCap(stretch.FrameAt(index), median, isForward);
                }
            }
        }

        /// <summary>主の道路の1断面。</summary>
        private sealed class Row
        {
            public Row(RoadFrame frame, StripProfile before, StripProfile after)
            {
                Frame = frame;
                Before = before;
                After = after;
                Left = frame.At(before.LeftOffset, before.Strips[0].LeftHeight);
                Right = frame.At(before.RightOffset, before.Strips[before.Strips.Count - 1].RightHeight);
            }

            public RoadFrame Frame { get; }

            public StripProfile Before { get; }

            public StripProfile After { get; set; }

            public Vec3 Left { get; }

            public Vec3 Right { get; }
        }

        private static bool IsSame(Vec3 a, Vec3 b) => (a - b).Plan.Length < SamePlace;

        private void AddPoint(Vec3 point)
        {
            if (_points.Count == 0 || !IsSame(point, _points[_points.Count - 1]))
            {
                _points.Add(point);
            }
        }

        private int IndexOf(JunctionStretch stretch, JunctionArm mouth) =>
            stretch.IndexOf(_outline.MouthDistance(mouth));

        /// <summary>口の線の上の点。外周を進む順。</summary>
        private IEnumerable<Vec3> AcrossMouth(JunctionArm mouth)
        {
            JunctionStretch stretch = _parts.StretchOf(mouth);
            int index = IndexOf(stretch, mouth);
            (RoadFrame frame, StripProfile profile) = stretch.RoadAt(index, index, mouth.Sign, true);
            return profile.Strips.Skip(1).Select(strip => frame.At(strip.LeftOffset, strip.LeftHeight));
        }

        /// <returns>主の道路を通せなければ false。</returns>
        private bool AddMain(ref bool keepsMedian)
        {
            if (!(_outline.Main is (JunctionArm first, JunctionArm second)))
            {
                return false;
            }

            JunctionStretch firstStretch = _parts.StretchOf(first);
            JunctionStretch secondStretch = _parts.StretchOf(second);
            int start = IndexOf(firstStretch, first);
            int end = IndexOf(secondStretch, second);
            if (firstStretch == secondStretch && first.Sign != second.Sign)
            {
                AddRowsAlong(firstStretch, start, end, !keepsMedian);
                return _rows.Count > 1;
            }

            if (first.Pass.Place != second.Pass.Place
                || Math.Abs(Math.PI - JunctionOutline.GapTo(first, second)) > StraightEnough)
            {
                return false;
            }

            // 縁のほうの、角にしないつなぎと同じ所で曲げ始める。
            double length = JunctionOutline.JoinLength(first.Road, second.Road);
            int leave = firstStretch.IndexOf(first.Distance + first.Sign * length);
            int arrive = secondStretch.IndexOf(second.Distance + second.Sign * length);
            if ((start - leave) * first.Sign < 0 || (end - arrive) * second.Sign < 0)
            {
                return false;
            }

            (RoadFrame from, StripProfile fromProfile) = firstStretch.RoadAt(leave, leave, -first.Sign, !keepsMedian);
            (RoadFrame to, StripProfile toProfile) = secondStretch.RoadAt(arrive, arrive, second.Sign, !keepsMedian);
            if (keepsMedian && !HasSameStrips(fromProfile, toProfile))
            {
                keepsMedian = false;
                return AddMain(ref keepsMedian);
            }

            AddRowsAlong(firstStretch, start, leave, !keepsMedian, -first.Sign);
            int leaveRow = _rows.Count - 1;
            AddCurve(from, fromProfile, to, toProfile);
            int arriveRow = _rows.Count;
            AddRowsAlong(secondStretch, arrive, end, !keepsMedian, second.Sign);
            Curve = new JunctionMainCurve(
                firstStretch.DistanceAt(leave), secondStretch.DistanceAt(arrive),
                _rows.Skip(leaveRow).Take(arriveRow - leaveRow + 1)
                    .Select(row => (row.Left.Plan, row.Right.Plan)).ToArray());
            return true;
        }

        private void AddRowsAlong(JunctionStretch stretch, int from, int to, bool cutsMedian, int sign = 0)
        {
            int step = sign != 0 ? sign : Math.Sign(to - from);
            IReadOnlyList<(double Start, double End)> cuts = cutsMedian
                ? Array.Empty<(double, double)>() : _parts.MedianCutsOn(stretch);
            (RoadFrame frame, StripProfile profile) = stretch.RoadAt(
                from, from == to ? from : from + step, step, cutsMedian || (from != to && IsCut(from)));
            _rows.Add(new Row(frame, profile, profile));
            bool wasCut = false;
            for (int i = from; i != to; i += step)
            {
                bool isCut = IsCut(i);
                AddMedianEnd(i, isCut);
                _rows[_rows.Count - 1].After = stretch.RoadAt(i, i + step, step, cutsMedian || isCut).Profile;
                (RoadFrame next, StripProfile nextProfile) = stretch.RoadAt(i + step, i, step, cutsMedian || isCut);
                _rows.Add(new Row(next, nextProfile, nextProfile));
            }

            AddMedianEnd(to, false);

            // 横断歩道の前では、中央分離帯を切る。
            bool IsCut(int index)
            {
                double middle = (stretch.DistanceAt(index) + stretch.DistanceAt(index + step)) / 2;
                return cuts.Any(cut => cut.Start < middle && middle < cut.End);
            }

            void AddMedianEnd(int index, bool isCut)
            {
                if (isCut != wasCut)
                {
                    _medianEnds.Add((stretch, index, isCut == step > 0));
                    wasCut = isCut;
                }
            }
        }

        /// <summary>2本の道路の間を曲げる。縁の点は、角にしないつなぎの点と重なる。</summary>
        private void AddCurve(RoadFrame from, StripProfile fromProfile, RoadFrame to, StripProfile toProfile)
        {
            Vec3 left = from.At(fromProfile.LeftOffset, 0);
            Vec3 right = from.At(fromProfile.RightOffset, 0);
            var leftCurve = new JunctionCurve(
                left.Plan, from.Direction, to.At(toProfile.LeftOffset, 0).Plan, to.Direction, double.PositiveInfinity);
            var rightCurve = new JunctionCurve(
                right.Plan, from.Direction, to.At(toProfile.RightOffset, 0).Plan, to.Direction, double.PositiveInfinity);
            bool isSame = HasSameStrips(fromProfile, toProfile);
            double[] places = isSame ? null : PlacesOf(fromProfile).Concat(PlacesOf(toProfile))
                .OrderByDescending(place => place).ToArray();
            for (int i = 1; i < JunctionEdge.JoinSteps; i++)
            {
                double t = (double)i / JunctionEdge.JoinSteps;
                double eased = JunctionCurve.Ease(t);
                Vec2 leftPoint = leftCurve.PointAt(t);
                Vec2 rightPoint = rightCurve.PointAt(t);
                Vec2 across = leftPoint - rightPoint;
                double half = across.Length / 2;
                double climb = to.Position.Y - from.Position.Y;
                var frame = new RoadFrame(
                    0, new Vec3((leftPoint + rightPoint) * 0.5, from.Position.Y + climb * eased),
                    across.Left().Normalized() * -1,
                    climb * 6 * t * (1 - t) / Math.Max(1, (to.Position - from.Position).Length),
                    double.PositiveInfinity, double.PositiveInfinity);
                StripProfile profile = isSame
                    ? Blend(fromProfile, toProfile, eased, half)
                    : Blend(Resample(fromProfile, places), Resample(toProfile, places), eased, half);
                _rows.Add(new Row(frame, profile, profile));
            }
        }

        private static bool HasSameStrips(StripProfile first, StripProfile second) =>
            first.Strips.Count == second.Strips.Count
            && first.Strips.Zip(second.Strips, (a, b) => a.Surface == b.Surface).All(isSame => isSame);

        /// <summary>左の端を1、右の端を-1とした、点の位置。</summary>
        private static IEnumerable<double> PlacesOf(StripProfile profile)
        {
            double half = (profile.LeftOffset - profile.RightOffset) / 2;
            double middle = (profile.LeftOffset + profile.RightOffset) / 2;
            return profile.Strips.Select(strip => (strip.LeftOffset - middle) / half).Append(-1);
        }

        /// <summary>形を変えずに、点を増やす。</summary>
        private static StripProfile Resample(StripProfile profile, double[] places)
        {
            double half = (profile.LeftOffset - profile.RightOffset) / 2;
            double middle = (profile.LeftOffset + profile.RightOffset) / 2;
            var strips = new List<SectionStrip>();
            for (int i = 1; i < places.Length; i++)
            {
                double from = middle + places[i - 1] * half;
                double to = middle + places[i] * half;
                strips.Add(new SectionStrip(SurfaceKind.Asphalt, false, from, HeightAt(from), to, HeightAt(to)));
            }

            return new StripProfile(strips, 0, 0);

            double HeightAt(double offset)
            {
                SectionStrip strip = profile.Strips.FirstOrDefault(other => offset >= other.RightOffset);
                strip = strip.LeftOffset > strip.RightOffset ? strip : profile.Strips[profile.Strips.Count - 1];
                double along = (strip.LeftOffset - offset) / (strip.LeftOffset - strip.RightOffset);
                along = Math.Max(0, Math.Min(1, along));
                return strip.LeftHeight + (strip.RightHeight - strip.LeftHeight) * along;
            }
        }

        /// <param name="half">車道の幅の半分を、この値に合わせる。</param>
        private static StripProfile Blend(StripProfile first, StripProfile second, double t, double half)
        {
            double left = Mix(first.LeftOffset, second.LeftOffset);
            double right = Mix(first.RightOffset, second.RightOffset);
            double middle = (left + right) / 2;
            double scale = half * 2 / (left - right);
            return new StripProfile(
                first.Strips.Zip(second.Strips, (a, b) => new SectionStrip(
                    a.Surface, false,
                    (Mix(a.LeftOffset, b.LeftOffset) - middle) * scale, Mix(a.LeftHeight, b.LeftHeight),
                    (Mix(a.RightOffset, b.RightOffset) - middle) * scale, Mix(a.RightHeight, b.RightHeight))),
                0, 0);

            double Mix(double a, double b) => a + (b - a) * t;
        }

        /// <summary>外周のうち、主の縁から離れて戻るまでの続きごとに、縁との間をふさぐ。</summary>
        /// <param name="area">外周の面積。</param>
        /// <returns>すき間や急な面ができるときは false。</returns>
        private bool FillBesideMain(double area)
        {
            double total = 0;
            for (int i = 1; i < _rows.Count; i++)
            {
                double part = -PolygonFiller.Area(new[]
                {
                    _rows[i - 1].Left.Plan, _rows[i].Left.Plan, _rows[i].Right.Plan, _rows[i - 1].Right.Plan,
                });
                if (part < 0)
                {
                    return false;
                }

                total += part;
            }

            (int Side, int Row)[] onMain = _points.Select(FindOnMain).ToArray();
            int start = Array.FindIndex(onMain, place => place.Side != 0);
            if (start < 0)
            {
                return false;
            }

            int count = _points.Count;
            for (int done = 0; done < count;)
            {
                int from = (start + done) % count;
                int length = 1;
                while (onMain[(from + length) % count].Side == 0)
                {
                    length++;
                }

                int to = (from + length) % count;
                done += length;
                int side = onMain[from].Side;
                if (side != onMain[to].Side || (length == 1 && Math.Abs(onMain[from].Row - onMain[to].Row) <= 1))
                {
                    continue;
                }

                List<Vec3> ring = Enumerable.Range(0, length + 1).Select(i => _points[(from + i) % count]).ToList();
                int step = Math.Sign(onMain[from].Row - onMain[to].Row);
                for (int row = onMain[to].Row + step; step != 0 && row != onMain[from].Row; row += step)
                {
                    ring.Add(side > 0 ? _rows[row].Left : _rows[row].Right);
                }

                if (!AddFill(ring, false))
                {
                    return false;
                }

                total += Math.Abs(PolygonFiller.Area(ring.Select(point => point.Plan).ToArray()));
            }

            return Math.Abs(total - area) <= area * AreaError;
        }

        /// <returns>左の縁なら1、右の縁なら-1、どちらでもなければ0。</returns>
        private (int Side, int Row) FindOnMain(Vec3 point)
        {
            for (int i = 0; i < _rows.Count; i++)
            {
                if (IsSame(point, _rows[i].Left))
                {
                    return (1, i);
                }

                if (IsSame(point, _rows[i].Right))
                {
                    return (-1, i);
                }
            }

            return (0, 0);
        }

        /// <param name="isLastResort">急な面ができても、面を張るか。</param>
        private bool AddFill(IReadOnlyList<Vec3> ring, bool isLastResort)
        {
            Vec3[] points = ring.Concat(_places).ToArray();
            if (!PolygonFiller.TryFill(ring, _places, out List<int> triangles))
            {
                if (!isLastResort)
                {
                    return false;
                }

                // 外周が自分と交わっている。1点から扇のように張る。
                triangles = new List<int>();
                for (int i = 0; i < ring.Count; i++)
                {
                    int next = (i + 1) % ring.Count;
                    if (Vec3.Cross(points[i] - points[ring.Count], points[next] - points[ring.Count]).Y > 0)
                    {
                        triangles.AddRange(new[] { ring.Count, i, next });
                    }
                }
            }

            for (int i = 0; i < triangles.Count && !isLastResort; i += 3)
            {
                Vec3 a = points[triangles[i]];
                Vec3 normal = Vec3.Cross(points[triangles[i + 1]] - a, points[triangles[i + 2]] - a);
                if (normal.Y > SmallestArea && normal.Plan.Length > normal.Y * SteepestSlope)
                {
                    return false;
                }
            }

            _fills.Add((points, triangles));
            return true;
        }

        private void AddRows(RoadMeshChunkBuilder chunk)
        {
            chunk.Break();
            for (int i = 1; i < _rows.Count; i++)
            {
                Row from = _rows[i - 1];
                Row to = _rows[i];
                if (from.After.Strips.Count == to.Before.Strips.Count)
                {
                    chunk.AddSpan(from.Frame, from.After, to.Frame, to.Before);
                }
                else
                {
                    AddZipper(chunk, PointsOf(from.Frame, from.After), PointsOf(to.Frame, to.Before));
                    chunk.Break();
                }
            }
        }

        private static Vec3[] PointsOf(RoadFrame frame, StripProfile profile)
        {
            SectionStrip last = profile.Strips[profile.Strips.Count - 1];
            return profile.Strips.Select(strip => frame.At(strip.LeftOffset, strip.LeftHeight))
                .Append(frame.At(last.RightOffset, last.RightHeight)).ToArray();
        }

        /// <summary>点の数が違う2つの断面の間に、面を張る。</summary>
        private static void AddZipper(RoadMeshChunkBuilder chunk, Vec3[] from, Vec3[] to)
        {
            var triangles = new List<int>();
            int a = 0;
            int b = 0;
            while (a + 1 < from.Length || b + 1 < to.Length)
            {
                bool movesFrom = b + 1 >= to.Length
                    || (a + 1 < from.Length && Along(from, a + 1) <= Along(to, b + 1));
                if (movesFrom)
                {
                    triangles.AddRange(new[] { from.Length + b, a + 1, a });
                    a++;
                }
                else
                {
                    triangles.AddRange(new[] { a, from.Length + b, from.Length + b + 1 });
                    b++;
                }
            }

            chunk.AddRoadSurface(from.Concat(to).ToArray(), triangles);

            static double Along(Vec3[] points, int index) =>
                (points[index] - points[0]).Length / (points[points.Length - 1] - points[0]).Length;
        }
    }
}
