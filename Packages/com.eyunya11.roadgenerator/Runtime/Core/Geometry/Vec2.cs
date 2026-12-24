using System;

namespace RoadGenerator.Core
{
    /// <summary>上から見た平面の座標。左手系なので、進む向きの左は <see cref="Left"/> で求める。</summary>
    public readonly struct Vec2
    {
        public Vec2(double x, double z)
        {
            X = x;
            Z = z;
        }

        public double X { get; }

        public double Z { get; }

        public double Length => Math.Sqrt(X * X + Z * Z);

        public static Vec2 operator +(Vec2 a, Vec2 b) => new Vec2(a.X + b.X, a.Z + b.Z);

        public static Vec2 operator -(Vec2 a, Vec2 b) => new Vec2(a.X - b.X, a.Z - b.Z);

        public static Vec2 operator *(Vec2 a, double scale) => new Vec2(a.X * scale, a.Z * scale);

        public static double Dot(Vec2 a, Vec2 b) => a.X * b.X + a.Z * b.Z;

        /// <summary>a から b へ左に曲がるとき、正になる。</summary>
        public static double Cross(Vec2 a, Vec2 b) => a.X * b.Z - a.Z * b.X;

        public Vec2 Normalized()
        {
            double length = Length;
            return length > 0 ? this * (1 / length) : new Vec2(0, 0);
        }

        public Vec2 Left() => new Vec2(-Z, X);

        /// <summary>左回りに回す。</summary>
        public Vec2 Rotate(double angle)
        {
            double cos = Math.Cos(angle);
            double sin = Math.Sin(angle);
            return new Vec2(X * cos - Z * sin, X * sin + Z * cos);
        }

        public override string ToString() => $"({X}, {Z})";
    }
}
