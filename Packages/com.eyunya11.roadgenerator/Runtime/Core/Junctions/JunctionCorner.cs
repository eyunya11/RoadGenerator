namespace RoadGenerator.Core
{
    /// <summary>隣り合う2つの口の間。</summary>
    public sealed class JunctionCorner
    {
        internal JunctionCorner(double length, bool isShortened, bool isCurve, Vec2 position)
        {
            Length = length;
            IsShortened = isShortened;
            IsCurve = isCurve;
            Position = position;
        }

        /// <summary>斜めに切り取る長さ。角にしなければ0。</summary>
        public double Length { get; }

        /// <summary>道路が短く、決まりの長さが入らなかったか。</summary>
        public bool IsShortened { get; }

        /// <summary>角にせず、なめらかにつないだか。</summary>
        public bool IsCurve { get; }

        /// <summary>車道の縁の上の、角の真ん中。</summary>
        public Vec2 Position { get; }
    }
}
