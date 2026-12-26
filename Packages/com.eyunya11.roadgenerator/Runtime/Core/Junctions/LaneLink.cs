using System.Collections.Generic;

namespace RoadGenerator.Core
{
    /// <summary>交差点に入る車線から、出る車線への道。口の番号は <see cref="Junction.Mouths"/> の順。</summary>
    public sealed class LaneLink
    {
        internal LaneLink(int fromMouth, int fromLane, int toMouth, int toLane, LaneTurn turn, IReadOnlyList<Vec3> path)
        {
            FromMouth = fromMouth;
            FromLane = fromLane;
            ToMouth = toMouth;
            ToLane = toLane;
            Turn = turn;
            Path = path;
        }

        public int FromMouth { get; }

        /// <summary>入る車線。進む向きに見て、左から0。</summary>
        public int FromLane { get; }

        public int ToMouth { get; }

        /// <summary>出る車線。進む向きに見て、左から0。</summary>
        public int ToLane { get; }

        public LaneTurn Turn { get; }

        /// <summary>車線の中央を通る線。入る口から出る口まで、1 m以下の間隔。</summary>
        public IReadOnlyList<Vec3> Path { get; }
    }
}
