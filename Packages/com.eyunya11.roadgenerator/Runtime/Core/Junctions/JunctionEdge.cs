using System;
using System.Collections.Generic;
using System.Linq;

namespace RoadGenerator.Core
{
    /// <summary>口から次の口までの縁に沿って、縁石、歩道、側面を張る。</summary>
    internal sealed class JunctionEdge
    {
        /// <summary>角にせずにつなぐ所の分け方。主の車道の面と、頂点を合わせるために変えない。</summary>
        internal const int JoinSteps = 8;

        private const int FewestSteps = 4;
        private const int MostSteps = 40;
        private const double SamePlace = 1e-6;
        private const double Parallel = 1e-12;
        private const double LongestRamp = 2 * KerbRamp.Length;
        private const int SearchSteps = 12;
        private const int HalvingSteps = 24;
        private const double ShortestStep = 1e-3;

        private readonly List<JunctionEdgeStation> _stations = new List<JunctionEdgeStation>();

        private readonly IReadOnlyList<MouthCrosswalk> _crosswalks;

        /// <param name="crosswalks">両端の口の横断歩道。前では、縁石を下げる。</param>
        public JunctionEdge(
            JunctionSide side, Func<JunctionEdgePiece, JunctionStretch> findStretch,
            IReadOnlyList<MouthCrosswalk> crosswalks, MeshQuality quality)
        {
            _crosswalks = crosswalks;
            for (int i = 0; i < side.Pieces.Count; i++)
            {
                int first = _stations.Count;
                AddPiece(findStretch(side.Pieces[i]), side.Pieces[i]);
                if (i > 0)
                {
                    AddBend(first, side.Bends[i - 1], quality.CurveError);
                }
            }

            MeasureAlong();
            LimitWidths(side.Pieces.Count > 2);
            LowerKerbs(side);
        }

        /// <summary>車道の縁の点と、進む向き。左が外。進む順。</summary>
        public IEnumerable<RoadFrame> Frames => _stations.Select(station => station.Frame);

        /// <summary>車道の縁の点。進む順。</summary>
        public IEnumerable<Vec3> Points => _stations.Select(station => station.Frame.At(0, 0));

        public void AddTo(RoadMeshChunkBuilder chunk)
        {
            chunk.Break();
            for (int i = 0; i < _stations.Count; i++)
            {
                JunctionEdgeStation station = _stations[i];
                StripProfile before = station.Before;
                StripProfile after = station.After;
                if (before == null || after == null || !before.Matches(after))
                {
                    // 断面が変わる所は、手前と先の両方の切り口をふさぐ。口では、片方が道路の側の断面になる。
                    if (before != null)
                    {
                        chunk.AddCap(station.Frame, before, true);
                    }

                    if (after != null)
                    {
                        chunk.AddCap(station.Frame, after, false);
                    }

                    chunk.Break();
                }

                if (after != null && i + 1 < _stations.Count)
                {
                    chunk.AddSpan(station.Frame, after, _stations[i + 1].Frame, _stations[i + 1].Before);
                }
            }
        }

        /// <summary>道路の縁に沿う部分。</summary>
        private void AddPiece(JunctionStretch stretch, JunctionEdgePiece piece)
        {
            int start = stretch.IndexOf(piece.Start);
            int end = stretch.IndexOf(piece.End);
            int step = piece.Side;
            if ((end - start) * step <= 0)
            {
                (RoadFrame frame, StripProfile profile) = stretch.EdgeAt(start, start, step);
                _stations.Add(new JunctionEdgeStation(frame, profile, profile));
                return;
            }

            int first = _stations.Count;
            for (int i = start; i != end; i += step)
            {
                (RoadFrame frame, StripProfile profile) = stretch.EdgeAt(i, i + step, step);
                JunctionEdgeStation last = _stations.Count > first ? _stations[_stations.Count - 1] : null;
                if (last != null && (last.Frame.Position - frame.Position).Length < SamePlace)
                {
                    last.After = profile;
                }
                else
                {
                    _stations.Add(new JunctionEdgeStation(frame, last == null ? profile : null, profile));
                }

                (RoadFrame nextFrame, StripProfile nextProfile) = stretch.EdgeAt(i + step, i, step);
                _stations.Add(new JunctionEdgeStation(nextFrame, nextProfile, null));
            }

            JunctionEdgeStation final = _stations[_stations.Count - 1];
            final.After = final.Before;
        }

        /// <summary>前の部分の終わりと、次の部分の始まりの間を曲げる。</summary>
        /// <param name="next">次の部分の始まりの番号。</param>
        private void AddBend(int next, JunctionBend bend, double error)
        {
            JunctionEdgeStation from = _stations[next - 1];
            JunctionEdgeStation to = _stations[next];
            Vec2 start = from.Frame.Position.Plan;
            Vec2 end = to.Frame.Position.Plan;
            double reach = bend.IsCorner ? Math.Min(bend.Before, bend.After) : double.PositiveInfinity;
            var curve = new JunctionCurve(start, from.Frame.Direction, end, to.Frame.Direction, reach);
            var profiles = new JunctionBendProfile(
                from.Before, to.After, start, from.Frame.Direction, end, to.Frame.Direction, bend);

            bool isBent = (end - start).Length > SamePlace && bend.Before + bend.After > SamePlace;
            int steps = !isBent ? 1 : bend.IsCorner ? StepsFor(curve.Turn, (end - start).Length, error) : JoinSteps;
            steps = profiles.IsSplit && steps % 2 == 1 ? steps + 1 : steps;
            double climb = to.Frame.Position.Y - from.Frame.Position.Y;
            double length = Math.Max(SamePlace, (end - start).Length);
            from.After = profiles.At(0, start, from.Frame.Direction, true);
            to.Before = profiles.At(1, end, to.Frame.Direction, false);
            var added = new List<JunctionEdgeStation>();
            foreach (double t in FindPlaces(steps, isBent && bend.IsCorner, curve))
            {
                Vec2 position = isBent ? curve.PointAt(t) : (start + end) * 0.5;
                Vec2 direction = isBent ? curve.DirectionAt(t) : from.Frame.Direction;
                (double height, double rate) = isBent && bend.IsCorner
                    ? curve.HeightAt(
                        t, from.Frame.Position.Y, from.Frame.Grade, to.Frame.Position.Y, to.Frame.Grade)
                    : (from.Frame.Position.Y + climb * JunctionCurve.Ease(t), climb * 6 * t * (1 - t));
                var frame = new RoadFrame(
                    0, new Vec3(position, height), direction, rate / length,
                    double.PositiveInfinity, double.PositiveInfinity);
                added.Add(new JunctionEdgeStation(
                    frame, profiles.At(t, position, direction, false), profiles.At(t, position, direction, true)));
            }

            _stations.InsertRange(next, added);
        }

        /// <summary>曲線の途中で断面を置く所。縁石の下がり方が変わる所も入れる。</summary>
        private IEnumerable<double> FindPlaces(int steps, bool isCorner, JunctionCurve curve)
        {
            List<double> places = Enumerable.Range(1, steps - 1).Select(i => (double)i / steps).ToList();
            foreach (MouthCrosswalk crosswalk in isCorner ? _crosswalks : Array.Empty<MouthCrosswalk>())
            {
                double[] samples = Enumerable.Range(0, SearchSteps + 1)
                    .Select(i => crosswalk.PlaceOf(curve.PointAt((double)i / SearchSteps))).ToArray();
                foreach (double wanted in crosswalk.Breaks)
                {
                    for (int i = 0; i < SearchSteps; i++)
                    {
                        if (samples[i] < wanted == samples[i + 1] < wanted)
                        {
                            continue;
                        }

                        double low = (double)i / SearchSteps;
                        double high = (double)(i + 1) / SearchSteps;
                        for (int step = 0; step < HalvingSteps; step++)
                        {
                            double middle = (low + high) / 2;
                            bool isBefore = crosswalk.PlaceOf(curve.PointAt(middle)) < wanted == samples[i] < wanted;
                            low = isBefore ? middle : low;
                            high = isBefore ? high : middle;
                        }

                        if (low > ShortestStep && low < 1 - ShortestStep
                            && places.All(place => Math.Abs(place - low) > ShortestStep))
                        {
                            places.Add(low);
                        }
                    }
                }
            }

            places.Sort();
            return places;
        }

        private void LowerKerbs(JunctionSide side)
        {
            var amounts = new double[_stations.Count];
            foreach (MouthCrosswalk crosswalk in _crosswalks)
            {
                if (crosswalk.Mouth == side.Start)
                {
                    LowerFrom(crosswalk, amounts, 0, 1);
                }

                if (crosswalk.Mouth == side.End)
                {
                    LowerFrom(crosswalk, amounts, _stations.Count - 1, -1);
                }
            }

            for (int i = 0; i < _stations.Count; i++)
            {
                JunctionEdgeStation station = _stations[i];
                double amount = amounts[i];
                bool isSame = ReferenceEquals(station.Before, station.After);
                station.Before = KerbRamp.Lower(station.Before, amount);
                station.After = isSame ? station.Before : KerbRamp.Lower(station.After, amount);
            }
        }

        /// <summary>
        /// 口から順に、縁石を下げる割合を入れる。角を回った先で、横断歩道の延長に入り直しても、もう下げない。
        /// </summary>
        private void LowerFrom(MouthCrosswalk crosswalk, double[] amounts, int start, int step)
        {
            double passed = _stations[start].Frame.Distance;
            double lowest = double.PositiveInfinity;
            for (int i = start; i >= 0 && i < amounts.Length; i += step)
            {
                RoadFrame frame = _stations[i].Frame;
                double place = crosswalk.PlaceOf(frame.Position.Plan);
                if (place >= -SamePlace && place <= lowest)
                {
                    lowest = place;
                    passed = frame.Distance;
                }

                double limit = 1 - Math.Abs(frame.Distance - passed) / LongestRamp;
                if (limit <= 0)
                {
                    return;
                }

                amounts[i] = Math.Max(amounts[i], Math.Min(crosswalk.AmountAt(frame.Position.Plan), limit));
            }
        }

        private static int StepsFor(double turn, double chord, double error)
        {
            double radius = chord / (2 * Math.Max(0.01, Math.Abs(Math.Sin(turn / 2))));
            double step = 2 * Math.Acos(1 - Math.Min(0.5, error / radius));
            return Math.Max(FewestSteps, Math.Min(MostSteps, (int)Math.Ceiling(Math.Abs(turn) / step)));
        }

        /// <summary>模様の座標に使う、縁に沿った長さを入れる。</summary>
        private void MeasureAlong()
        {
            double along = 0;
            for (int i = 0; i < _stations.Count; i++)
            {
                RoadFrame frame = _stations[i].Frame;
                along += i == 0 ? 0 : (frame.Position.Plan - _stations[i - 1].Frame.Position.Plan).Length;
                _stations[i].Frame = frame.WithDistance(along);
            }
        }

        /// <summary>隣の断面と交わる所と、向かいの縁石との真ん中で、幅を止める。</summary>
        private void LimitWidths(bool facesItself)
        {
            var limits = Enumerable.Repeat(double.PositiveInfinity, _stations.Count).ToArray();
            for (int i = 0; i + 1 < _stations.Count; i++)
            {
                RoadFrame first = _stations[i].Frame;
                RoadFrame second = _stations[i + 1].Frame;
                Vec2 firstOut = first.Direction.Left();
                Vec2 secondOut = second.Direction.Left();
                double cross = Vec2.Cross(firstOut, secondOut);
                if (cross > Parallel)
                {
                    Vec2 gap = second.Position.Plan - first.Position.Plan;
                    limits[i] = Math.Min(limits[i], Math.Max(0, Vec2.Cross(gap, secondOut) / cross));
                    limits[i + 1] = Math.Min(limits[i + 1], Math.Max(0, Vec2.Cross(gap, firstOut) / cross));
                }
            }

            if (facesItself)
            {
                for (int i = 0; i < limits.Length; i++)
                {
                    limits[i] = Math.Min(limits[i], FindFacing(i) / 2);
                }
            }

            // 口の外の断面は、道路のメッシュのものなので狭めない。
            for (int i = 0; i < limits.Length; i++)
            {
                JunctionEdgeStation station = _stations[i];
                station.Before = i > 0 ? station.Before?.Narrow(limits[i]) : station.Before;
                station.After = i + 1 < limits.Length ? station.After?.Narrow(limits[i]) : station.After;
            }
        }

        /// <summary>外を向いて、同じ縁の別の所にぶつかるまでの長さ。</summary>
        private double FindFacing(int index)
        {
            Vec2 position = _stations[index].Frame.Position.Plan;
            Vec2 outward = _stations[index].Frame.Direction.Left();
            double nearest = double.PositiveInfinity;
            for (int i = 0; i + 1 < _stations.Count; i++)
            {
                if (i == index || i + 1 == index)
                {
                    continue;
                }

                Vec2 start = _stations[i].Frame.Position.Plan - position;
                Vec2 line = _stations[i + 1].Frame.Position.Plan - position - start;
                double cross = Vec2.Cross(outward, line);
                if (Math.Abs(cross) < Parallel)
                {
                    continue;
                }

                double distance = Vec2.Cross(start, line) / cross;
                double along = Vec2.Cross(start, outward) / cross;
                if (distance > SamePlace && along >= 0 && along <= 1)
                {
                    nearest = Math.Min(nearest, distance);
                }
            }

            return nearest;
        }
    }
}
