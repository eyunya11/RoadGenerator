using System;
using System.Collections.Generic;

namespace RoadGenerator.Core
{
    /// <summary>交差点と横断歩道から決まる、道路のメッシュへの注文。</summary>
    public sealed class RoadExtras
    {
        public RoadExtras(IReadOnlyList<RoadGap> gaps, IReadOnlyList<RoadMark> marks)
        {
            Gaps = gaps;
            Marks = marks;
        }

        public static RoadExtras None { get; } = new RoadExtras(Array.Empty<RoadGap>(), Array.Empty<RoadMark>());

        /// <summary>交差点に入るので、道路の面を張らない区間。</summary>
        public IReadOnlyList<RoadGap> Gaps { get; }

        /// <summary>断面の線のほかに引く線。</summary>
        public IReadOnlyList<RoadMark> Marks { get; }
    }
}
