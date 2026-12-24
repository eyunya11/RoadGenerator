namespace RoadGenerator.Core
{
    /// <summary>中心線を作る部品。直線か曲線の1つ分。</summary>
    public abstract class PlanSegment
    {
        protected PlanSegment(double startDistance, double length)
        {
            StartDistance = startDistance;
            Length = length;
        }

        /// <summary>道路の始点から、この部品の始まりまでの距離。</summary>
        public double StartDistance { get; }

        public double Length { get; }

        public double EndDistance => StartDistance + Length;

        /// <param name="along">この部品の始まりからの距離。0から <see cref="Length"/> まで。</param>
        public abstract PlanPoint PointAt(double along);

        /// <summary>いちばん近い点の、この部品の始まりからの距離。</summary>
        public abstract double NearestAlong(Vec2 position);
    }
}
