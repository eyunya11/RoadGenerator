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

        public bool IsFinite => IsNumber(X) && IsNumber(Y) && IsNumber(Z);

        public override string ToString() => $"({X}, {Y}, {Z})";

        private static bool IsNumber(double value) => !double.IsNaN(value) && !double.IsInfinity(value);
    }
}
