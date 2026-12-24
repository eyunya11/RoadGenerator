namespace RoadGenerator.Core
{
    /// <summary>選んだ範囲の、つかんで動かせる端。</summary>
    public sealed class RangeHandle
    {
        internal RangeHandle(int roadId, int index, bool isStart, double offset, Vec3 position)
        {
            RoadId = roadId;
            Index = index;
            IsStart = isStart;
            Offset = offset;
            Position = position;
        }

        public int RoadId { get; }

        /// <summary><see cref="Road.Ranges"/> での番号。</summary>
        public int Index { get; }

        public bool IsStart { get; }

        /// <summary>中心線から左へ測った位置。</summary>
        public double Offset { get; }

        public Vec3 Position { get; }
    }
}
