using System;
using System.Linq;

namespace RoadGenerator.Core
{
    /// <summary>2本の道路の間で曲がる所の、縁の外側の断面。</summary>
    internal sealed class JunctionBendProfile
    {
        private const double Tolerance = 1e-9;

        private readonly StripProfile _from;
        private readonly StripProfile _to;
        private readonly bool _isBlended;
        private readonly bool _isCut;
        private readonly double _widest;
        private readonly Vec2 _outerStart;
        private readonly Vec2 _outerLine;

        public JunctionBendProfile(
            StripProfile from, StripProfile to, Vec2 start, Vec2 startDirection, Vec2 end, Vec2 endDirection,
            JunctionBend bend)
        {
            bool hasFrom = HasWalk(from);
            bool hasTo = HasWalk(to);

            // 片方にだけ歩道があれば、その断面のまま角を回る。
            _from = hasTo && !hasFrom ? to : from;
            _to = hasFrom && !hasTo ? from : to;
            _isBlended = hasFrom == hasTo && CanBlend(from, to);
            IsSplit = hasFrom == hasTo && !_isBlended;

            _isCut = bend.IsCorner && (hasFrom || hasTo);
            _widest = Math.Max(_from.LeftOffset, _to.LeftOffset) + bend.Cut / 2;
            _outerStart = start + startDirection.Left() * _from.LeftOffset;
            _outerLine = end + endDirection.Left() * _to.LeftOffset - _outerStart;
        }

        /// <summary>面の並びが違うので、真ん中で切り替えるか。</summary>
        public bool IsSplit { get; }

        /// <param name="t">曲がり始めが0、終わりが1。</param>
        /// <param name="isAfter">先の面の始まりか。</param>
        public StripProfile At(double t, Vec2 position, Vec2 direction, bool isAfter)
        {
            double eased = JunctionCurve.Ease(t);
            StripProfile profile = _isBlended && t > 0 && t < 1 ? Blend(_from, _to, eased)
                : t < 0.5 || (t == 0.5 && !isAfter) ? _from : _to;
            if (t <= 0 || t >= 1)
            {
                return profile;
            }

            double width = _from.LeftOffset + (_to.LeftOffset - _from.LeftOffset) * eased;
            if (_isCut)
            {
                // 歩道の外側は、両端をまっすぐに結ぶ。
                Vec2 outward = direction.Left();
                double cross = Vec2.Cross(outward, _outerLine);
                double onLine = Vec2.Cross(_outerStart - position, _outerLine) / cross;
                width = Math.Abs(cross) > Tolerance && onLine > 0 ? Math.Min(onLine, _widest) : width;
            }

            return SetWidth(profile, width);
        }

        private static bool HasWalk(StripProfile profile) => profile.Strips.Any(
            strip => strip.Surface == SurfaceKind.Sidewalk || strip.Surface == SurfaceKind.Kerb);

        private static bool CanBlend(StripProfile first, StripProfile second) =>
            first.Strips.Count == second.Strips.Count
            && first.Strips.Zip(second.Strips, (a, b) => IsUpright(a) == IsUpright(b)).All(isSame => isSame);

        private static bool IsUpright(SectionStrip strip) => strip.LeftOffset - strip.RightOffset <= Tolerance;

        private static StripProfile Blend(StripProfile first, StripProfile second, double t)
        {
            return new StripProfile(
                first.Strips.Zip(second.Strips, (a, b) => new SectionStrip(
                    t < 0.5 ? a.Surface : b.Surface, false,
                    Mix(a.LeftOffset, b.LeftOffset), Mix(a.LeftHeight, b.LeftHeight),
                    Mix(a.RightOffset, b.RightOffset), Mix(a.RightHeight, b.RightHeight))),
                Mix(first.LeftBottom, second.LeftBottom), Mix(first.RightBottom, second.RightBottom));

            double Mix(double a, double b) => a + (b - a) * t;
        }

        /// <summary>いちばん外の点だけを動かす。</summary>
        private static StripProfile SetWidth(StripProfile profile, double width)
        {
            double outer = profile.LeftOffset;
            return new StripProfile(
                profile.Strips.Select(strip => new SectionStrip(
                    strip.Surface, strip.IsDashed, Move(strip.LeftOffset), strip.LeftHeight,
                    Move(strip.RightOffset), strip.RightHeight)),
                profile.LeftBottom, profile.RightBottom);

            double Move(double offset) => offset >= outer - Tolerance ? width : Math.Min(offset, width);
        }
    }
}
