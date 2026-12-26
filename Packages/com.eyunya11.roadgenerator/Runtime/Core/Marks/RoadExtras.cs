using System;
using System.Collections.Generic;
using System.Linq;

namespace RoadGenerator.Core
{
    /// <summary>交差点と横断歩道から決まる、道路のメッシュへの注文。</summary>
    public sealed class RoadExtras : IEquatable<RoadExtras>
    {
        public RoadExtras(IReadOnlyList<RoadGap> gaps, IReadOnlyList<RoadMark> marks)
            : this(
                gaps, marks, Array.Empty<RoadMark>(), Array.Empty<PlacedCrosswalk>(),
                Array.Empty<(double Start, double End)>())
        {
        }

        internal RoadExtras(
            IReadOnlyList<RoadGap> gaps, IReadOnlyList<RoadMark> marks, IReadOnlyList<RoadMark> texts,
            IReadOnlyList<PlacedCrosswalk> crosswalks, IReadOnlyList<(double Start, double End)> shortDashes)
        {
            Gaps = gaps;
            Marks = marks;
            Texts = texts;
            Crosswalks = crosswalks;
            ShortDashes = shortDashes;
        }

        public static RoadExtras None { get; } = new RoadExtras(Array.Empty<RoadGap>(), Array.Empty<RoadMark>());

        /// <summary>交差点に入るので、道路の面を張らない区間。</summary>
        public IReadOnlyList<RoadGap> Gaps { get; }

        /// <summary>断面の線のほかに引く線。</summary>
        public IReadOnlyList<RoadMark> Marks { get; }

        /// <summary>路面の文字。交差点の中にかかる分も入る。</summary>
        public IReadOnlyList<RoadMark> Texts { get; }

        /// <summary>途中の横断歩道。描かないものも入る。</summary>
        public IReadOnlyList<PlacedCrosswalk> Crosswalks { get; }

        /// <summary>切れ目で短くなったので、破線を引かない範囲。</summary>
        internal IReadOnlyList<(double Start, double End)> ShortDashes { get; }

        /// <summary>中身が同じなら、同じ道路から同じメッシュができる。</summary>
        public bool Equals(RoadExtras other) =>
            other != null && Gaps.SequenceEqual(other.Gaps) && ShortDashes.SequenceEqual(other.ShortDashes)
            && AreSame(Crosswalks, other.Crosswalks, (a, b) =>
                a.Id == b.Id && a.Start == b.Start && a.End == b.End && a.IsVisible == b.IsVisible
                && a.HasButton == b.HasButton)
            && AreSame(Marks, other.Marks, IsSame) && AreSame(Texts, other.Texts, IsSame);

        public override bool Equals(object other) => Equals(other as RoadExtras);

        public override int GetHashCode() => (Gaps.Count, Marks.Count, Texts.Count, Crosswalks.Count).GetHashCode();

        private static bool IsSame(RoadMark a, RoadMark b) =>
            a.Surface == b.Surface && a.Corners.Zip(b.Corners, (p, q) => p.X == q.X && p.Z == q.Z).All(isSame => isSame);

        private static bool AreSame<T>(IReadOnlyList<T> a, IReadOnlyList<T> b, Func<T, T, bool> isSame) =>
            a.Count == b.Count && !a.Where((item, i) => !isSame(item, b[i])).Any();
    }
}
