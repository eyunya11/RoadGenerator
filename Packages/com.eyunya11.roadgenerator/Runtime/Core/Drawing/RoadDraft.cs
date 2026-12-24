using System;
using System.Collections.Generic;

namespace RoadGenerator.Core
{
    /// <summary>引いている途中の道路。</summary>
    [Serializable]
    public class RoadDraft
    {
        public string TypeId;

        /// <summary>置いた点。</summary>
        public List<Vec3> Points = new List<Vec3>();

        /// <summary>道路から引き始めたときの、その道路の向き。なければ両方0。</summary>
        public double StartX;

        public double StartZ;

        /// <summary>2本同時に引くか。</summary>
        public bool IsParallel;

        /// <summary>2本の中心線の間隔。正なら進む向きの右、負なら左に、2本目を作る。</summary>
        public double ParallelGap;

        public Vec2? StartDirection => StartX == 0 && StartZ == 0 ? (Vec2?)null : new Vec2(StartX, StartZ);

        public void SetStartDirection(Vec2? direction)
        {
            StartX = direction?.X ?? 0;
            StartZ = direction?.Z ?? 0;
        }
    }
}
