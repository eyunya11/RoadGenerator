using System;

namespace RoadGenerator.Core
{
    /// <summary>坂の整え方。</summary>
    [Serializable]
    public sealed class SlopePlan
    {
        public SlopeKind Kind;

        /// <summary>端から、坂の折れ点までの長さ（m）。0以下なら自動。区間の4分の1より長くはならない。</summary>
        public double EaseLength;

        /// <summary><see cref="SlopeKind.Hill"/> で、真ん中の折れ点を上げる高さ（m）。負なら下げる。</summary>
        public double Rise;
    }
}
