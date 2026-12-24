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

        /// <summary>左右が同じか。片側にだけ進む車線しかない断面は、同じとみなさない。</summary>
        public bool IsSymmetric
        {
            get
            {
                RoadSection reversed = Reversed();
                return Enumerable.Range(0, Bands.Count).All(i => IsSame(Bands[i], reversed.Bands[i], HasLineAfter(i)));
            }
        }

        public RoadSection Clone()
        {
            var copy = (RoadSection)MemberwiseClone();
            copy.Bands = Bands.Select(band => band.Clone()).ToList();
            return copy;
        }

        /// <summary>道路の始点と終点を入れ替えて見た断面。</summary>
        public RoadSection Reversed()
        {
            RoadSection reversed = Clone();
            reversed.Bands.Reverse();
            for (int i = 0; i < reversed.Bands.Count; i++)
            {
                SectionBand band = reversed.Bands[i];
                if (band.Kind == BandKind.Lane && band.Direction != LaneDirection.Both)
                {
                    band.Direction = band.Direction == LaneDirection.Forward
                        ? LaneDirection.Backward : LaneDirection.Forward;
                }

                // 境目の線は左の帯が持つので、1つずれる。いちばん右の帯の線は使わないので、そのまま残す。
                SectionBand line = Bands[i < Bands.Count - 1 ? Bands.Count - 2 - i : i];
                band.RightLine = line.RightLine;
                band.RightLineColor = line.RightLineColor;
            }

            return reversed;
        }

        /// <summary>その帯と右隣の帯との境目に、線を引けるか。</summary>
        public bool HasLineAfter(int index) =>
            index + 1 < Bands.Count && IsRoad(Bands[index]) && IsRoad(Bands[index + 1])
            && (Bands[index].Kind == BandKind.Lane || Bands[index + 1].Kind == BandKind.Lane);

        private static bool IsRoad(SectionBand band) => band.Kind == BandKind.Lane || band.Kind == BandKind.Shoulder;

        private static bool IsSame(SectionBand a, SectionBand b, bool hasLine) =>
            a.Kind == b.Kind && a.Width.Equals(b.Width)
            && (a.Kind != BandKind.Lane || a.Direction == b.Direction)
            && (!hasLine || (a.RightLine == b.RightLine && a.RightLineColor == b.RightLineColor));

        private static bool IsSize(double value) => value >= 0 && !double.IsInfinity(value);
    }
}
