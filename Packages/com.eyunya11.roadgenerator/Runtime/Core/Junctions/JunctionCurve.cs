using System;

namespace RoadGenerator.Core
{
    /// <summary>2本の縁の間をつなぐ、なめらかな曲線。</summary>
    internal readonly struct JunctionCurve
    {
        private const double LongestHandle = 0.9;

        private readonly Vec2 _start;
        private readonly Vec2 _startHandle;
        private readonly Vec2 _endHandle;
        private readonly Vec2 _end;

        /// <param name="reach">縁の交点までの短いほうの長さ。曲線がこれを越えないようにする。なければ無限大。</param>
        public JunctionCurve(Vec2 start, Vec2 startDirection, Vec2 end, Vec2 endDirection, double reach)
        {
            Turn = Math.Atan2(Vec2.Cross(startDirection, endDirection), Vec2.Dot(startDirection, endDirection));

            // この長さにすると、円弧とほとんど同じ形になる。
            double cos = Math.Cos(Turn / 4);
            Handle = Math.Min((end - start).Length / (3 * cos * cos), LongestHandle * reach);
            _start = start;
            _startHandle = start + startDirection * Handle;
            _endHandle = end - endDirection * Handle;
            _end = end;
        }

        /// <summary>曲がる角度。左が正。</summary>
        public double Turn { get; }

        /// <summary>両端で、元の縁にどれだけ沿うか。</summary>
        public double Handle { get; }

        public Vec2 PointAt(double t)
        {
            double s = 1 - t;
            return _start * (s * s * s) + _startHandle * (3 * s * s * t) + _endHandle * (3 * s * t * t)
                + _end * (t * t * t);
        }

        public Vec2 DirectionAt(double t)
        {
            double s = 1 - t;
            return ((_startHandle - _start) * (s * s) + (_endHandle - _startHandle) * (2 * s * t)
                + (_end - _endHandle) * (t * t)).Normalized();
        }

        /// <summary>両端で、元の縁の坂にそのままつながる高さ。</summary>
        /// <returns>高さと、t が1増えるごとの変わり方。</returns>
        public (double Height, double Rate) HeightAt(
            double t, double start, double startGrade, double end, double endGrade)
        {
            double s = 1 - t;
            double near = start + startGrade * Handle;
            double far = end - endGrade * Handle;
            return (
                start * (s * s * s) + near * (3 * s * s * t) + far * (3 * s * t * t) + end * (t * t * t),
                3 * ((near - start) * (s * s) + (far - near) * (2 * s * t) + (end - far) * (t * t)));
        }

        /// <summary>両端で変わり方が0になる割合。</summary>
        public static double Ease(double t) => t * t * (3 - 2 * t);
    }
}
