using System.Collections.Generic;

namespace RoadGenerator.Core
{
    /// <summary>道路を直す操作を決める前の、できあがり。</summary>
    public sealed class EditPreview
    {
        internal EditPreview(
            RoadNetwork network, EditResult result, IReadOnlyCollection<int> changedRoadIds,
            IReadOnlyList<PlacedWarning> warnings, RoadShape shape = null)
        {
            Network = network;
            Error = result.Error;
            RoadId = result.RoadId;
            ChangedRoadIds = changedRoadIds;
            Warnings = warnings;
            Shape = shape;
        }

        /// <summary>直したあとの道路網の写し。断ったときは、元と同じ中身。</summary>
        public RoadNetwork Network { get; }

        public EditError Error { get; }

        /// <summary>直した道路。つながってまとまったら、残ったほう。いくつも動かしたときは0。</summary>
        public int RoadId { get; }

        /// <summary><see cref="RoadId"/> の道路の形。変わった道路でなければ null。</summary>
        public RoadShape Shape { get; }

        /// <summary>変わった道路と消えた道路。断ったときは空。</summary>
        public IReadOnlyCollection<int> ChangedRoadIds { get; }

        public IReadOnlyList<PlacedWarning> Warnings { get; }
    }
}
