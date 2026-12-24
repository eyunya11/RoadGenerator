using System;

namespace RoadGenerator.Core
{
    /// <summary>画面から奥へ伸びる光線。マウスが指しているものを調べるときに使う。</summary>
    public readonly struct Ray3
    {
        /// <param name="direction">長さは1でなくてよい。</param>
        public Ray3(Vec3 origin, Vec3 direction)
        {
            double length = direction.Length;
            Origin = origin;
            Direction = new Vec3(direction.X / length, direction.Y / length, direction.Z / length);
        }

        public Vec3 Origin { get; }

        /// <summary>長さは1。</summary>
        public Vec3 Direction { get; }

        public Vec3 PointAt(double distance) => new Vec3(
            Origin.X + Direction.X * distance, Origin.Y + Direction.Y * distance, Origin.Z + Direction.Z * distance);

        /// <summary>点にいちばん近づく所までの、始点からの距離。点が後ろにあれば0。</summary>
        public double DistanceTo(Vec3 point) => Math.Max(0, Vec3.Dot(point - Origin, Direction));

        /// <summary>点との、いちばん近い所での離れ。</summary>
        public double GapTo(Vec3 point) => (point - PointAt(DistanceTo(point))).Length;
    }
}
