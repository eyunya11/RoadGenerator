using System;

namespace RoadGenerator.Core
{
    /// <summary>道路の端の点。つながる道路どうしが共有する。</summary>
    [Serializable]
    public class RoadNode
    {
        public int Id;
        public Vec3 Position;

        /// <summary>ほかの道路の途中に付いているとき、その道路の番号。付いていなければ0。</summary>
        public int OnRoadId;

        /// <summary>付いている道路の始点から測った距離。</summary>
        public double OnRoadDistance;

        public RoadNode Clone() => (RoadNode)MemberwiseClone();
    }
}
