using System;
using System.Collections.Generic;

namespace RoadGenerator.Core
{
    /// <summary>今の位置に点を置いたときの、できあがり。</summary>
    public sealed class DrawingPreview
    {
        /// <summary>できあがりの道路網。作れないときは、元と同じ中身。</summary>
        public RoadNetwork Network { get; internal set; }

        /// <summary>元の道路網から変わった道路。作れないときは空。</summary>
        public IReadOnlyCollection<int> ChangedRoadIds { get; internal set; } = Array.Empty<int>();

        /// <summary>作れない理由。</summary>
        public EditError Error { get; internal set; }

        /// <summary>最後に置いた点からの、上から見た長さ。</summary>
        public double Length { get; internal set; }

        /// <summary>前の区間から曲がる角度。左が正。前の区間がなければ、引き始めの道路の向きから測る。</summary>
        public double Angle { get; internal set; }

        /// <summary>最後に置いた点にできるカーブの半径。カーブがなければ無限大。</summary>
        public double Radius { get; internal set; } = double.PositiveInfinity;

        /// <summary>最後に置いた点からの勾配。上りが正。</summary>
        public double Grade { get; internal set; }

        /// <summary>変わった道路にある警告。</summary>
        public IReadOnlyList<PlacedWarning> Warnings { get; internal set; } = Array.Empty<PlacedWarning>();
    }
}
