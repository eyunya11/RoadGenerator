namespace RoadGenerator.Core
{
    /// <summary>警告と、その場所。</summary>
    public readonly struct PlacedWarning
    {
        public PlacedWarning(Vec3 position, RoadWarning warning)
        {
            Position = position;
            Warning = warning;
        }

        public Vec3 Position { get; }

        public RoadWarning Warning { get; }
    }
}
