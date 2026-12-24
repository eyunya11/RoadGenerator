using System;

namespace RoadGenerator.Core
{
    /// <summary>道路の途中の角。</summary>
    [Serializable]
    public class RoadCorner
    {
        public Vec3 Position;
        public CornerMode Mode;

        /// <summary><see cref="CornerMode.Fixed"/> のときの半径。</summary>
        public double Radius;

        /// <summary><see cref="CornerMode.Free"/> にする前の決め方。</summary>
        public CornerMode ModeBeforeFree;

        // ここから下は Free のときに使う。どれも、角の点から直線に沿って測った距離。
        public double StartLength;
        public double StartHandle;
        public double EndHandle;
        public double EndLength;

        public bool IsFinite =>
            Position.IsFinite && Vec3.IsNumber(Radius)
            && Vec3.IsNumber(StartLength) && Vec3.IsNumber(StartHandle)
            && Vec3.IsNumber(EndHandle) && Vec3.IsNumber(EndLength);

        public RoadCorner Clone() => (RoadCorner)MemberwiseClone();

        /// <summary>道路の向きを逆にしたときの角。</summary>
        internal RoadCorner Reversed()
        {
            RoadCorner reversed = Clone();
            reversed.StartLength = EndLength;
            reversed.StartHandle = EndHandle;
            reversed.EndHandle = StartHandle;
            reversed.EndLength = StartLength;
            return reversed;
        }
    }
}
