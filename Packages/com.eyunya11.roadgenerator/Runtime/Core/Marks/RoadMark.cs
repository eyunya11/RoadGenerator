using System.Collections.Generic;
using System.Linq;

namespace RoadGenerator.Core
{
    /// <summary>路面と同じ高さに引く線の1本。上から見て、凸の四角。</summary>
    public sealed class RoadMark
    {
        /// <summary>はじめの2つの辺が、道路を横切るように渡す。先にこの辺で切るので、まわりの面が細かくならない。</summary>
        /// <param name="nearLeft">1つ目の横切る辺の、左の端。</param>
        /// <param name="nearRight">1つ目の横切る辺の、右の端。</param>
        /// <param name="farRight">2つ目の横切る辺の、右の端。</param>
        /// <param name="farLeft">2つ目の横切る辺の、左の端。</param>
        public RoadMark(Vec2 nearLeft, Vec2 nearRight, Vec2 farRight, Vec2 farLeft, SurfaceKind surface)
        {
            Corners = new[] { nearLeft, nearRight, farRight, farLeft };
            Surface = surface;
        }

        /// <summary>角の4点。まわりを順に進む。</summary>
        public IReadOnlyList<Vec2> Corners { get; }

        public SurfaceKind Surface { get; }

        internal RoadMark MoveBy(Vec2 shift)
        {
            Vec2[] moved = Corners.Select(corner => corner + shift).ToArray();
            return new RoadMark(moved[0], moved[1], moved[2], moved[3], Surface);
        }
    }
}
