using System;

namespace RoadGenerator.Core
{
    /// <summary>
    /// 道路に沿った距離を、道路の形が変わったあとの距離に直す。
    /// 動いていない側の点からの長さを保つ。短くなって入らないときは、動いた側の半分だけを詰める。
    /// </summary>
    internal sealed class DistanceMapper
    {
        private const double AtEnd = 1e-6;
        private const double SamePoint = 1e-9;

        private readonly RoadShape _before;
        private readonly RoadShape _after;
        private readonly bool _isReversed;
        private readonly bool _keepsStart;
        private readonly bool _keepsEnd;
        private readonly RoadLegs _old;
        private readonly RoadLegs _new;

        // 始点側と終点側から数えて、動いていない点の数。
        private readonly int _sameAtStart;
        private readonly int _sameAtEnd;

        /// <param name="isReversed">道路の向きが逆になったか。</param>
        /// <param name="keepsStart">元の始点が、いまも道路の端か。</param>
        /// <param name="keepsEnd">元の終点が、いまも道路の端か。</param>
        public DistanceMapper(
            RoadShape before, RoadShape after, bool isReversed = false, bool keepsStart = true, bool keepsEnd = true)
        {
            _before = before;
            _after = after;
            _isReversed = isReversed;
            _keepsStart = keepsStart;
            _keepsEnd = keepsEnd;
            _old = new RoadLegs(before, false);
            _new = new RoadLegs(after, isReversed);

            int most = Math.Min(_old.Count, _new.Count);
            _sameAtStart = keepsStart ? CountSame(most, false) : 0;
            _sameAtEnd = CountSame(most - _sameAtStart, true);
        }

        public RoadRange Map(RoadRange range)
        {
            RoadRange mapped = range.Clone();
            if (_isReversed && range.Side != RoadSide.Both)
            {
                mapped.Side = range.Side == RoadSide.Left ? RoadSide.Right : RoadSide.Left;
            }

            if (range.Start < range.End)
            {
                mapped.Start = MapEnd(_isReversed ? range.End : range.Start);
                mapped.End = MapEnd(_isReversed ? range.Start : range.End);
            }

            return mapped;
        }

        /// <summary>場所だけを直す。高さは変えない。</summary>
        public RoadHeight Map(RoadHeight height) =>
            new RoadHeight { Distance = Map(height.Distance), Height = height.Height };

        public double Map(double distance)
        {
            double mapped = _new.ToDistance(MapLine(_old.ToLine(distance)));
            return _isReversed ? _after.Length - mapped : mapped;
        }

        private double MapEnd(double distance)
        {
            // 道路の端まで届いていた範囲は、端が動いても端まで届かせる。
            if (_keepsStart && distance <= AtEnd)
            {
                return _isReversed ? _after.Length - distance : distance;
            }

            if (_keepsEnd && distance >= _before.Length - AtEnd)
            {
                double beyond = distance - _before.Length;
                return _isReversed ? -beyond : _after.Length + beyond;
            }

            return Map(distance);
        }

        private int CountSame(int most, bool fromEnd)
        {
            int count = 0;
            while (count < most)
            {
                Vec2 a = _old.PointAt(fromEnd ? _old.Count - 1 - count : count);
                Vec2 b = _new.PointAt(fromEnd ? _new.Count - 1 - count : count);
                if ((a - b).Length > SamePoint)
                {
                    break;
                }

                count++;
            }

            return count;
        }

        private double MapLine(double line)
        {
            int leg = _old.LegAt(line);
            int added = _new.Count - _old.Count;
            int firstSameAtEnd = _old.Count - _sameAtEnd;
            if (leg + 1 < _sameAtStart)
            {
                return line - _old.StartOf(leg) + _new.StartOf(leg);
            }

            if (leg >= firstSameAtEnd)
            {
                return line - _old.StartOf(leg) + _new.StartOf(leg + added);
            }

            if (added == 0)
            {
                bool isStartMoved = leg >= _sameAtStart;
                bool isEndMoved = leg + 1 < firstSameAtEnd;
                return _new.StartOf(leg) + MapOnLeg(leg, line - _old.StartOf(leg), isStartMoved, isEndMoved);
            }

            // 点の数が変わった所は、動いていない点の間を同じ割合で移す。
            int from = Math.Max(0, _sameAtStart - 1);
            int to = Math.Min(_old.Count - 1, firstSameAtEnd);
            return Stretch(
                line, _old.StartOf(from), _old.StartOf(to), _new.StartOf(from), _new.StartOf(to + added));
        }

        private double MapOnLeg(int leg, double along, bool isStartMoved, bool isEndMoved)
        {
            double oldLength = _old.StartOf(leg + 1) - _old.StartOf(leg);
            double newLength = _new.StartOf(leg + 1) - _new.StartOf(leg);
            if (isStartMoved == isEndMoved)
            {
                return Stretch(along, 0, oldLength, 0, newLength);
            }

            return isEndMoved
                ? Hold(along, oldLength, newLength, _old.CurveBefore(leg + 1), _new.CurveBefore(leg + 1))
                : newLength - Hold(
                    oldLength - along, oldLength, newLength, _old.CurveAfter(leg), _new.CurveAfter(leg));
        }

        /// <summary>動いていない点からの長さを保つ。動いた角のカーブの上にあるものは、カーブと一緒に動かす。</summary>
        /// <param name="along">動いていない点からの長さ。</param>
        private static double Hold(double along, double oldLength, double newLength, double oldCurve, double newCurve)
        {
            // カーブが広がって直線を埋めても、カーブがなくなっても、上にあったものがつぶれないように場所を残す。
            double share = oldLength > 0 ? newLength * oldCurve / oldLength : 0;
            double oldEdge = oldLength - oldCurve;
            double newEdge = newLength - Math.Min(share, Math.Max(oldCurve, newCurve));
            if (along > oldEdge)
            {
                return Stretch(along, oldEdge, oldLength, newEdge, newLength);
            }

            double half = newEdge / 2;
            return oldEdge <= newEdge || along <= half ? along : Stretch(along, half, oldEdge, half, newEdge);
        }

        private static double Stretch(double value, double oldStart, double oldEnd, double newStart, double newEnd)
        {
            double size = oldEnd - oldStart;
            return size > 0 ? newStart + (newEnd - newStart) * (value - oldStart) / size : newStart;
        }
    }
}
