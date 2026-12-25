namespace RoadGenerator.Core
{
    /// <summary>設備を決めるための、口の所の断面と、交差点の中での役目。</summary>
    public sealed class MouthTraits
    {
        /// <summary>中央線か中央分離帯がある。</summary>
        public bool HasCenterLine;

        /// <summary>左右のどちらかに歩道がある。</summary>
        public bool HasSidewalk;

        public bool HasBothSidewalks;

        /// <summary>主の道路の口。</summary>
        public bool IsMain;

        /// <summary>交差点に入る車線がある。</summary>
        public bool HasEntry;
    }
}
