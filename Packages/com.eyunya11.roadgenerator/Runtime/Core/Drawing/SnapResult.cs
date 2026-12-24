using System;
using System.Collections.Generic;

namespace RoadGenerator.Core
{
    /// <summary>次の点を置く所。</summary>
    public sealed class SnapResult
    {
        public Vec3 Position { get; internal set; }

        public SnapKind Kind { get; internal set; }

        /// <summary>2つのものが重なる所に吸い付いたとき、もう一方。</summary>
        public SnapKind Second { get; internal set; }

        /// <summary>吸い付いた道路。道路でなければ0。</summary>
        public int RoadId { get; internal set; }

        /// <summary>吸い付いた道路の向き。端では、道路の外へ向かう向き。道路でなければ null。</summary>
        public Vec2? RoadDirection { get; internal set; }

        public IReadOnlyList<SnapGuide> Guides { get; internal set; } = Array.Empty<SnapGuide>();
    }
}
