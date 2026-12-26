using System;

namespace RoadGenerator.Core
{
    /// <summary>道路の途中の横断歩道。</summary>
    [Serializable]
    public class RoadCrosswalk
    {
        public int Id;

        public int RoadId;

        /// <summary>横断歩道の中心の、道路の始点から中心線に沿って測った距離。</summary>
        public double Distance;

        /// <summary>押しボタン式の信号があるか。</summary>
        public bool HasButton;

        public RoadCrosswalk Clone() => (RoadCrosswalk)MemberwiseClone();
    }
}
