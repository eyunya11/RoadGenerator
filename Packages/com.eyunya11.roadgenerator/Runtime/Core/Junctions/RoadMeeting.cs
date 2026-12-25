namespace RoadGenerator.Core
{
    /// <summary>上から見て、2本の道路の中心線が交わる所。</summary>
    public readonly struct RoadMeeting
    {
        public RoadMeeting(double firstDistance, double secondDistance, Vec2 position, double angle)
        {
            FirstDistance = firstDistance;
            SecondDistance = secondDistance;
            Position = position;
            Angle = angle;
        }

        /// <summary>1本目の始点から、中心線に沿って測った距離。</summary>
        public double FirstDistance { get; }

        public double SecondDistance { get; }

        public Vec2 Position { get; }

        /// <summary>交わる角度のうち、小さいほう。0から直角まで（ラジアン）。</summary>
        public double Angle { get; }

        internal RoadMeeting Swapped() => new RoadMeeting(SecondDistance, FirstDistance, Position, Angle);
    }
}
