namespace RoadGenerator.Core
{
    /// <summary>断面の片側だけにかかる設定。</summary>
    internal sealed class SideOptions
    {
        public bool HasSidewalk = true;

        /// <summary>縁石を下げる割合。0で元の高さ、1で車道と同じ高さ。</summary>
        public double KerbDrop;

        /// <summary>縁石を下げきった区間か。縁石の幅が、歩道の面の斜面になる。</summary>
        public bool IsKerbGone;

        public LineChoice? OuterLine;
    }
}
