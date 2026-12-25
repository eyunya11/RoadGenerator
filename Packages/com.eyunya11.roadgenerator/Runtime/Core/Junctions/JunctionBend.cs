namespace RoadGenerator.Core
{
    /// <summary>外周が、ある道路の縁から次の道路の縁へ移る所。</summary>
    internal sealed class JunctionBend
    {
        /// <param name="gap">2本の道路の間の角度。0から2π。</param>
        /// <param name="isCorner">縁どうしが交わり、角になるか。</param>
        public JunctionBend(double gap, bool isCorner)
        {
            Gap = gap;
            IsCorner = isCorner;
        }

        public double Gap { get; }

        public bool IsCorner { get; }

        /// <summary>斜めに切り取る長さ。角でなければ0。</summary>
        public double Cut { get; set; }

        /// <summary>縁の交点から、曲がり始める所までの長さ。</summary>
        public double Before { get; set; }

        /// <summary>縁の交点から、曲がり終わる所までの長さ。</summary>
        public double After { get; set; }

        public bool IsShortened { get; set; }

        public void Shrink(double scale)
        {
            Before *= scale;
            After *= scale;
            IsShortened |= IsCorner;
        }
    }
}
