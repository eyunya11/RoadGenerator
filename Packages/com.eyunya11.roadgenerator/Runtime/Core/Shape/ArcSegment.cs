using System;

namespace RoadGenerator.Core
{
    public sealed class ArcSegment : PlanSegment
    {
        private readonly Vec2 _startDirection;
        private readonly double _radius;
        private readonly double _side;
        private readonly Vec2 _center;

        /// <param name="turn">曲がる角度。左へ曲がるとき正。</param>
        public ArcSegment(double startDistance, Vec2 start, Vec2 startDirection, double radius, double turn)
            : base(startDistance, radius * Math.Abs(turn))
        {
            _startDirection = startDirection;
            _radius = radius;
            _side = Math.Sign(turn);
            _center = start + startDirection.Left() * (_side * radius);
        }

        public override PlanPoint PointAt(double along)
        {
            Vec2 direction = _startDirection.Rotate(_side * along / _radius);
            return new PlanPoint(_center - direction.Left() * (_side * _radius), direction, _side / _radius);
        }

        public override double NearestAlong(Vec2 position)
        {
            Vec2 from = _startDirection.Left() * -_side;
            Vec2 to = position - _center;
            double angle = _side * Math.Atan2(Vec2.Cross(from, to), Vec2.Dot(from, to));
            double along = (angle < 0 ? angle + 2 * Math.PI : angle) * _radius;
            if (along <= Length)
            {
                return along;
            }

            double toStart = (PointAt(0).Position - position).Length;
            double toEnd = (PointAt(Length).Position - position).Length;
            return toStart < toEnd ? 0 : Length;
        }
    }
}
