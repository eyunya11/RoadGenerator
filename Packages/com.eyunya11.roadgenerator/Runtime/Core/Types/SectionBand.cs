using System;

namespace RoadGenerator.Core
{
    /// <summary>断面を作る帯の1つ分。</summary>
    [Serializable]
    public class SectionBand
    {
        public BandKind Kind;
        public double Width;

        /// <summary>車線の進む向き。ほかの帯では使わない。</summary>
        public LaneDirection Direction;

        /// <summary>右隣の帯との境目に引く線。</summary>
        public LineStyle RightLine;

        public LineColor RightLineColor;

        public SectionBand Clone() => (SectionBand)MemberwiseClone();
    }
}
