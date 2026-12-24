using System.Collections.Generic;
using System.Linq;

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

        internal static IEnumerable<PlacedWarning> Find(RoadShape shape, RoadType type) =>
            RoadChecker.Check(shape, type)
                .Select(warning => new PlacedWarning(shape.PointAt(warning.Distance).Position, warning));
    }
}
