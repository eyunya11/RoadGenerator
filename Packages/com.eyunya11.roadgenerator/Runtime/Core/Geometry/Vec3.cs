using System;

namespace RoadGenerator.Core
{
    /// <summary>位置。Yが上の左手系。Unityでも保存できるように、公開フィールドで持つ。</summary>
    [Serializable]
    public struct Vec3
    {
        public double X;
        public double Y;
        public double Z;

        public Vec3(double x, double y, double z)
        {
            X = x;
            Y = y;
            Z = z;
        }

        public Vec3(Vec2 plan, double height)
            : this(plan.X, height, plan.Z)
        {
        }

        public Vec2 Plan => new Vec2(X, Z);

        public double Length => Math.Sqrt(X * X + Y * Y + Z * Z);

        public bool IsFinite => IsNumber(X) && IsNumber(Y) && IsNumber(Z);

        public static Vec3 operator +(Vec3 a, Vec3 b) => new Vec3(a.X + b.X, a.Y + b.Y, a.Z + b.Z);

        public static Vec3 operator -(Vec3 a, Vec3 b) => new Vec3(a.X - b.X, a.Y - b.Y, a.Z - b.Z);

        public static Vec3 operator *(Vec3 a, double scale) => new Vec3(a.X * scale, a.Y * scale, a.Z * scale);

        public static double Dot(Vec3 a, Vec3 b) => a.X * b.X + a.Y * b.Y + a.Z * b.Z;

        public static Vec3 Cross(Vec3 a, Vec3 b) =>
            new Vec3(a.Y * b.Z - a.Z * b.Y, a.Z * b.X - a.X * b.Z, a.X * b.Y - a.Y * b.X);

        public override string ToString() => $"({X}, {Y}, {Z})";

        internal static bool IsNumber(double value) => !double.IsNaN(value) && !double.IsInfinity(value);
    }
}
