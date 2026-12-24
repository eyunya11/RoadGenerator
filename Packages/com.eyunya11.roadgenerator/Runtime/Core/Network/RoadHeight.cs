using System;

namespace RoadGenerator.Core
{
    /// <summary>道路の途中の高さ。坂の勾配を、角のない所で変えるために使う。上から見た形には影響しない。</summary>
    [Serializable]
    public class RoadHeight
    {
        /// <summary>道路の始点から、中心線に沿って測った距離。道路の外と、端や角と重なるものは使わない。</summary>
        public double Distance;

        /// <summary>前後の勾配が交わる高さ。丸めるので、道路の高さは少しずれる。</summary>
        public double Height;

        public bool IsFinite => Vec3.IsNumber(Distance) && Vec3.IsNumber(Height);

        public RoadHeight Clone() => (RoadHeight)MemberwiseClone();
    }
}
