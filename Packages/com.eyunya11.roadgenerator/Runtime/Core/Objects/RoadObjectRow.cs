using System;

namespace RoadGenerator.Core
{
    /// <summary>道路に沿って並べる物の、並べ方。</summary>
    [Serializable]
    public class RoadObjectRow
    {
        /// <summary>置く物の間隔の下限（m）。</summary>
        public const double ShortestSpacing = 1;

        /// <summary>置くか。場所ごとの変更があれば、そちらを優先する。</summary>
        public bool IsOn;

        /// <summary>置く側。場所ごとの変更で置くときは、変更のほうの側を使う。</summary>
        public RoadSide Side;

        /// <summary>歩道の車道側の端から外へ測った距離（m）。歩道がなければ、道路の外側の端から測る。</summary>
        public double EdgeDistance;

        /// <summary>間隔（m）。1つ目は、始点から間隔の半分の所に置く。</summary>
        public double Spacing;

        internal bool IsValid =>
            EdgeDistance >= 0 && Vec3.IsNumber(EdgeDistance) && Spacing >= ShortestSpacing && Vec3.IsNumber(Spacing);

        /// <summary>場所ごとの変更がないとき、その側に置くか。</summary>
        internal bool IsOnAt(RoadSide side) => IsOn && (Side == RoadSide.Both || Side == side);

        public RoadObjectRow Clone() => (RoadObjectRow)MemberwiseClone();
    }
}
