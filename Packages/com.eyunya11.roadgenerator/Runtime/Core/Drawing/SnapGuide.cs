namespace RoadGenerator.Core
{
    /// <summary>吸い付いた線。画面に描いて知らせる。</summary>
    public readonly struct SnapGuide
    {
        public SnapGuide(Vec2 origin, Vec2 direction)
        {
            Origin = origin;
            Direction = direction;
        }

        public Vec2 Origin { get; }

        /// <summary>長さは1。</summary>
        public Vec2 Direction { get; }
    }
}
