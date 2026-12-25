namespace RoadGenerator.Core
{
    /// <summary>断面で、基準と違う点の種類。</summary>
    public enum RoadTypeNoteKind
    {
        LaneWidth,
        ShoulderWidth,
        SidewalkWidth,
        KerbHeight,

        /// <summary>歩道か側溝が、車線と車線の間にある。</summary>
        BetweenLanes,

        /// <summary>街路樹を置く歩道が狭い。</summary>
        SidewalkForTrees,
    }
}
