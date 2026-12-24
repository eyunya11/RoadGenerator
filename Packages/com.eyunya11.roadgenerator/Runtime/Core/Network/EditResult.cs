using System;
using System.Collections.Generic;

namespace RoadGenerator.Core
{
    /// <summary>編集の結果。</summary>
    public sealed class EditResult
    {
        private EditResult(EditError error, int roadId, IReadOnlyList<int> changedRoadIds)
        {
            Error = error;
            RoadId = roadId;
            ChangedRoadIds = changedRoadIds;
        }

        /// <summary>断ったときは false。道路網は何も変わっていない。</summary>
        public bool Success => Error == EditError.None;

        public EditError Error { get; }

        /// <summary>編集した道路。点を動かしたときは0。引いた道路がほかの道路とまとまったら、残ったほう。</summary>
        public int RoadId { get; }

        /// <summary>作り直す道路の番号。小さい順。消えた道路も入る。</summary>
        public IReadOnlyList<int> ChangedRoadIds { get; }

        internal static EditResult Failed(EditError error) => new EditResult(error, 0, Array.Empty<int>());

        internal static EditResult Done(int roadId, IEnumerable<int> changedRoadIds) =>
            new EditResult(EditError.None, roadId, new List<int>(new SortedSet<int>(changedRoadIds)));
    }
}
