namespace RoadGenerator.Core
{
    /// <summary>断面で、基準と違う点。形は作れるので、知らせるだけにする。</summary>
    public sealed class RoadTypeNote
    {
        internal RoadTypeNote(RoadTypeNoteKind kind, int bandIndex, double actual, double limit)
        {
            Kind = kind;
            BandIndex = bandIndex;
            Actual = actual;
            Limit = limit;
        }

        public RoadTypeNoteKind Kind { get; }

        /// <summary>帯の番号。帯によらないものでは -1。</summary>
        public int BandIndex { get; }

        /// <summary>今の値（m）。大きさの問題でなければ0。</summary>
        public double Actual { get; }

        /// <summary>基準の値（m）。大きさの問題でなければ0。</summary>
        public double Limit { get; }
    }
}
