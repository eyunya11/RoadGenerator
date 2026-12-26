using System.Collections.Generic;
using System.Linq;
using RoadGenerator.Core;

namespace RoadGenerator.UnityEditorTools
{
    /// <summary>設備を変えるために選んだ交差点。まとまったり離れたりしても、選んだ場所を含む交差点を指す。</summary>
    public sealed class JunctionSelection
    {
        // 選んだ点か交わり。選んでいなければ0。
        private int _placeId;

        // 口の番号は、まとまったり離れたりすると別の口を指すので、選んだときの交差点を覚えておく。
        private int _mouth;
        private IReadOnlyList<int> _placeIds;
        private int _mouthCount;

        public bool IsEmpty => _placeId == 0;

        public void Select(int placeId)
        {
            _placeId = placeId;
            _mouth = 0;
        }

        public void Clear() => _placeId = 0;

        /// <returns>選んでいないか、なくなっていれば null。</returns>
        public Junction Find(RoadIndex index) => IsEmpty ? null : index.JunctionAt(_placeId);

        /// <summary>選んだ口の番号。1から数える。すべての口なら0。</summary>
        public int MouthOf(Junction junction) =>
            _mouth != 0 && junction.Mouths.Count == _mouthCount && junction.PlaceIds.SequenceEqual(_placeIds) ? _mouth : 0;

        /// <param name="number">1から数えた番号。すべての口なら0。</param>
        public void SelectMouth(Junction junction, int number)
        {
            _mouth = number;
            _placeIds = junction.PlaceIds;
            _mouthCount = junction.Mouths.Count;
        }
    }
}
