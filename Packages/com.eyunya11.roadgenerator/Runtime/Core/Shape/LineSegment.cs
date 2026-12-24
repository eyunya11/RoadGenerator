using System;

namespace RoadGenerator.Core
{
    public sealed class LineSegment : PlanSegment
    {
        private readonly Vec2 _start;
        private readonly Vec2 _direction;

        public LineSegment(double startDistance, Vec2 start, Vec2 direction, double length)
            : base(startDistance, length)
        {
            _start = start;
            _direction = direction;
        }

        public override PlanPoint PointAt(double along) =>
            new PlanPoint(_start + _direction * along, _direction, 0);

        public override double NearestAlong(Vec2 position) =>
            Math.Max(0, Math.Min(Length, Vec2.Dot(position - _start, _direction)));
    }
}
