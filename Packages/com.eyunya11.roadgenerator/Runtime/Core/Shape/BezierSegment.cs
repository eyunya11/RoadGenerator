using System;

namespace RoadGenerator.Core
{
    /// <summary>4つの制御点で決まる曲線。距離は、数値積分の表で求める。</summary>
    public sealed class BezierSegment : PlanSegment
    {
        private const int Steps = 64;
        private const double SlowestSpeed = 1e-6;

        private static readonly double[] GaussPoints =
            { -0.9061798459386640, -0.5384693101056831, 0, 0.5384693101056831, 0.9061798459386640 };

        private static readonly double[] GaussWeights =
            { 0.2369268850561891, 0.4786286704993665, 0.5688888888888889, 0.4786286704993665, 0.2369268850561891 };

        private readonly Vec2[] _controls;
        private readonly double[] _lengths;

        private BezierSegment(double startDistance, Vec2[] controls, double[] lengths)
            : base(startDistance, lengths[Steps])
        {
            _controls = controls;
            _lengths = lengths;

            double sharpest = 0;
            for (int i = 0; i <= Steps * 4; i++)
            {
                sharpest = Math.Max(sharpest, Math.Abs(PointAtParameter((double)i / (Steps * 4)).Curvature));
            }

            SmallestRadius = sharpest > 0 ? 1 / sharpest : double.PositiveInfinity;
        }

        /// <summary>いちばん急な所の半径。</summary>
        public double SmallestRadius { get; }

        public static BezierSegment Create(double startDistance, Vec2 start, Vec2 startHandle, Vec2 endHandle, Vec2 end)
        {
            Vec2[] controls = { start, startHandle, endHandle, end };
            var lengths = new double[Steps + 1];
            for (int i = 0; i < Steps; i++)
            {
                lengths[i + 1] = lengths[i] + Integrate(controls, (double)i / Steps, (double)(i + 1) / Steps);
            }

            return new BezierSegment(startDistance, controls, lengths);
        }

        public override PlanPoint PointAt(double along) => PointAtParameter(ParameterAt(along));

        public override double NearestAlong(Vec2 position)
        {
            int best = 0;
            double bestGap = double.PositiveInfinity;
            for (int i = 0; i <= Steps; i++)
            {
                double gap = (Position(_controls, (double)i / Steps) - position).Length;
                if (gap < bestGap)
                {
                    best = i;
                    bestGap = gap;
                }
            }

            // 前後の区間の中で、曲線の向きと直角になる所を探す。
            double low = (double)Math.Max(0, best - 1) / Steps;
            double high = (double)Math.Min(Steps, best + 1) / Steps;
            for (int i = 0; i < 60; i++)
            {
                double middle = (low + high) / 2;
                double ahead = Vec2.Dot(position - Position(_controls, middle), Velocity(_controls, middle));
                if (ahead > 0)
                {
                    low = middle;
                }
                else
                {
                    high = middle;
                }
            }

            return LengthTo((low + high) / 2);
        }

        private static Vec2 Position(Vec2[] c, double t)
        {
            double u = 1 - t;
            return c[0] * (u * u * u) + c[1] * (3 * u * u * t) + c[2] * (3 * u * t * t) + c[3] * (t * t * t);
        }

        private static Vec2 Velocity(Vec2[] c, double t)
        {
            double u = 1 - t;
            return (c[1] - c[0]) * (3 * u * u) + (c[2] - c[1]) * (6 * u * t) + (c[3] - c[2]) * (3 * t * t);
        }

        private static Vec2 Acceleration(Vec2[] c, double t) =>
            (c[2] - c[1] * 2 + c[0]) * (6 * (1 - t)) + (c[3] - c[2] * 2 + c[1]) * (6 * t);

        private static double Integrate(Vec2[] controls, double from, double to)
        {
            double half = (to - from) / 2;
            double middle = (from + to) / 2;
            double sum = 0;
            for (int i = 0; i < GaussPoints.Length; i++)
            {
                sum += GaussWeights[i] * Velocity(controls, middle + half * GaussPoints[i]).Length;
            }

            return sum * half;
        }

        private double LengthTo(double t)
        {
            int step = Math.Min(Steps - 1, (int)(t * Steps));
            return Math.Min(Length, _lengths[step] + Integrate(_controls, (double)step / Steps, t));
        }

        private double ParameterAt(double along)
        {
            int step = Array.BinarySearch(_lengths, along);
            step = Math.Max(0, Math.Min(Steps - 1, step >= 0 ? step : ~step - 1));
            double low = (double)step / Steps;
            double high = (double)(step + 1) / Steps;
            double size = _lengths[step + 1] - _lengths[step];
            double t = size > 0 ? low + (high - low) * (along - _lengths[step]) / size : low;
            for (int i = 0; i < 4; i++)
            {
                double speed = Velocity(_controls, t).Length;
                if (speed < SlowestSpeed)
                {
                    break;
                }

                double error = _lengths[step] + Integrate(_controls, low, t) - along;
                t = Math.Max(low, Math.Min(high, t - error / speed));
            }

            return t;
        }

        private PlanPoint PointAtParameter(double t)
        {
            Vec2 position = Position(_controls, t);

            // 制御点が重なっていると、端で速さが0になる。少し内側で向きを求める。
            double inner = Velocity(_controls, t).Length < SlowestSpeed ? t + (t < 0.5 ? 1e-4 : -1e-4) : t;
            Vec2 velocity = Velocity(_controls, inner);
            double speed = velocity.Length;
            double curvature = Vec2.Cross(velocity, Acceleration(_controls, inner)) / (speed * speed * speed);
            return new PlanPoint(position, velocity.Normalized(), curvature);
        }
    }
}
