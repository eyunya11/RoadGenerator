using System;
using System.Collections.Generic;
using System.Linq;

namespace RoadGenerator.Core
{
    /// <summary>道路の断面。帯を左から右へ並べる。</summary>
    [Serializable]
    public class RoadSection
    {
        public List<SectionBand> Bands = new List<SectionBand>();

        /// <summary>車道から縁石の上までの高さ。</summary>
        public double KerbHeight = 0.15;

        /// <summary>縁石の幅。歩道や中央分離帯の幅に含める。</summary>
        public double KerbWidth = 0.15;

        /// <summary>車道から歩道の面までの高さ。</summary>
        public double SidewalkHeight = 0.05;

        public bool IsValid =>
            Bands != null
            && Bands.Any(band => band.Kind == BandKind.Lane)
            && Bands.All(band => band.Width > 0 && !double.IsInfinity(band.Width))
            && IsSize(KerbHeight) && IsSize(KerbWidth) && IsSize(SidewalkHeight);

        private static bool IsSize(double value) => value >= 0 && !double.IsInfinity(value);
    }
}
