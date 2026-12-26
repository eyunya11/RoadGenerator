namespace RoadGenerator.Core
{
    /// <summary>画質と場所ごとの変更に合わせて、断面を変える設定。</summary>
    internal sealed class SectionOptions
    {
        /// <summary>車道の中央を高くするか。</summary>
        public bool Crown = true;

        /// <summary>縁石の段差を作るか。</summary>
        public bool KerbShape = true;

        /// <summary>線の分の帯を分けるか。</summary>
        public bool Lines = true;

        public bool DashedLines = true;

        /// <summary>中央分離帯を、車道の高さで埋めるか。</summary>
        public bool CutsMedian;

        public SideOptions Left = new SideOptions();

        public SideOptions Right = new SideOptions();

        public LineChoice? CenterLine;

        public LineChoice? LaneLine;
    }
}
