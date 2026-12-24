using System;

namespace RoadGenerator.Core
{
    /// <summary>場所ごとの変更。種類の設定より優先し、重なったときはリストの後ろのものを使う。</summary>
    [Serializable]
    public class RoadRange
    {
        /// <summary>始まり。道路の始点から、中心線に沿って測った距離。</summary>
        public double Start;

        public double End;

        /// <summary>縁石、歩道、外側線を変えるときに使う。</summary>
        public RoadSide Side;

        public RangeKind Kind;

        /// <summary>線を変えるときの引き方。</summary>
        public LineStyle Style;

        /// <summary>線を変えるときの色。</summary>
        public LineColor Color;

        /// <summary><see cref="RangeKind.Form"/> のときの形。</summary>
        public RoadForm Form;

        public RoadRange Clone() => (RoadRange)MemberwiseClone();
    }
}
