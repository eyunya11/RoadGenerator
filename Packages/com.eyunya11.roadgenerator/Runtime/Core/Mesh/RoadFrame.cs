using System;

namespace RoadGenerator.Core
{
    /// <summary>断面を置く場所。</summary>
    internal readonly struct RoadFrame
    {
        private readonly Vec3 _position;
        private readonly double _leftLimit;
        private readonly double _rightLimit;

        /// <param name="position">メッシュの原点から見た位置。</param>
        public RoadFrame(
            double distance, Vec3 position, Vec2 direction, double grade, double leftLimit, double rightLimit)
        {
            Distance = distance;
            _position = position;
            Direction = direction;
            Grade = grade;
            _leftLimit = leftLimit;
            _rightLimit = rightLimit;
        }

        public double Distance { get; }

        public Vec2 Direction { get; }

        public double Grade { get; }

        /// <summary>断面の上の点。とがる角では、内側の点を隣の断面と交わらない所で止める。</summary>
        public Vec3 At(double offset, double height)
        {
            double inside = Math.Max(-_rightLimit, Math.Min(_leftLimit, offset));
            return new Vec3(_position.Plan + Direction.Left() * inside, _position.Y + height);
        }

        /// <summary>断面の上の点を、位置0にした場所。</summary>
        /// <param name="side">逆を向くなら-1。</param>
        public RoadFrame MoveTo(double offset, double height, int side)
        {
            double left = Math.Max(0, _leftLimit - offset);
            double right = Math.Max(0, _rightLimit + offset);
            return new RoadFrame(
                Distance, At(offset, height), Direction * side, Grade * side,
                side > 0 ? left : right, side > 0 ? right : left);
        }

        public RoadFrame WithDistance(double distance) =>
            new RoadFrame(distance, _position, Direction, Grade, _leftLimit, _rightLimit);

        public Vec3 Position => _position;

        /// <summary>断面の左の点から右の点へ張る面の、表の向き。</summary>
        public Vec3 Normal(double leftOffset, double leftHeight, double rightOffset, double rightHeight)
        {
            var forward = new Vec3(Direction, Grade);
            var across = new Vec3(Direction.Left() * (rightOffset - leftOffset), rightHeight - leftHeight);
            Vec3 normal = Vec3.Cross(forward, across);
            double length = normal.Length;
            return length > 0
                ? new Vec3(normal.X / length, normal.Y / length, normal.Z / length)
                : new Vec3(0, 1, 0);
        }
    }
}
