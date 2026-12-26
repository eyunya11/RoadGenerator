namespace RoadGenerator.Core
{
    /// <summary>交差点に置いた物の1つ。</summary>
    public sealed class JunctionObject
    {
        internal JunctionObject(JunctionObjectKind kind, Vec3 position, Vec2 facing)
        {
            Kind = kind;
            Position = position;
            Facing = facing;
        }

        public JunctionObjectKind Kind { get; }

        /// <summary>道路網から見た、根元の位置。</summary>
        public Vec3 Position { get; }

        /// <summary>上から見た、表の向き。長さは1。</summary>
        public Vec2 Facing { get; }
    }
}
