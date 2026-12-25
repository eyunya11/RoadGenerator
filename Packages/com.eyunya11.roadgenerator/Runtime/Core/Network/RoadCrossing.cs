using System;

namespace RoadGenerator.Core
{
    /// <summary>道路どうしが、途中で交わる場所。</summary>
    [Serializable]
    public class RoadCrossing
    {
        public int Id;

        public int FirstRoadId;

        /// <summary>道路の始点から、中心線に沿って測った距離。</summary>
        public double FirstDistance;

        /// <summary>もう1本の道路。自分自身と交わるときは <see cref="FirstRoadId"/> と同じ。</summary>
        public int SecondRoadId;

        public double SecondDistance;

        /// <summary>交わる場所。高さは、主の道路の路面。もう一方の道路を、この高さに合わせる。</summary>
        public Vec3 Position;

        /// <summary>編集のたびに決め直す。</summary>
        public CrossingKind Kind;

        /// <summary>「交差点にしない」と決めたか。</summary>
        public bool IsIgnored;

        /// <summary>交差点を作る所か。</summary>
        public bool IsJunction => Kind == CrossingKind.Junction && !IsIgnored;

        public bool IsFinite =>
            Vec3.IsNumber(FirstDistance) && Vec3.IsNumber(SecondDistance) && Position.IsFinite;

        public RoadCrossing Clone() => (RoadCrossing)MemberwiseClone();

        internal bool Uses(int roadId) => FirstRoadId == roadId || SecondRoadId == roadId;
    }
}
