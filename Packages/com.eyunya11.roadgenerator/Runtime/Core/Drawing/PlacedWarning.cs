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

        /// <summary>道路ごとの警告のあとに、交差点の警告を並べる。消えた道路と、形を作れない道路は飛ばす。</summary>
        internal static IReadOnlyList<PlacedWarning> Find(RoadIndex index, IReadOnlyCollection<int> roadIds) => (
            from id in roadIds
            let shape = index.Shape(id)
            where shape != null
            from warning in RoadChecker.Check(shape, index.Types.Find(index.Network.FindRoad(id).TypeId))
            select new PlacedWarning(shape.PointAt(warning.Distance).Position, warning))
            .Concat(JunctionChecker.Check(index, roadIds)).ToArray();
    }
}
