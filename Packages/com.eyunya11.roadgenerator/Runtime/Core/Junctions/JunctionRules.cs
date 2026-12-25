using System;
using System.Collections.Generic;
using System.Linq;

namespace RoadGenerator.Core
{
    /// <summary>道路の種類から、交差点の決まりを選ぶ。</summary>
    public static class JunctionRules
    {
        private const int LanesOfFirstClass = 4;
        private const int SpeedOfSecondClass = 40;

        // 斜めに切り取る長さ（m）。小さいほうの級の道路で決まる。1級どうしだけ別。
        private static readonly double[] Lengths = { 12, 10, 5, 3 };

        /// <returns>1から4。数が小さいほど大きい道路。</returns>
        public static int ClassOf(RoadType type)
        {
            RoadType valid = StandardRoadTypes.OrMissing(type);
            if (valid.SectionFor(RoadForm.Auto).Bands.Count(band => band.Kind == BandKind.Lane) >= LanesOfFirstClass)
            {
                return 1;
            }

            return !HasCenterLine(valid) ? 4 : valid.DesignSpeed >= SpeedOfSecondClass ? 2 : 3;
        }

        /// <summary>角を斜めに切り取る長さ（m）。</summary>
        public static double CornerLength(int firstClass, int secondClass) =>
            Lengths[Math.Max(firstClass, secondClass) - 1];

        /// <summary>信号が立つような交差点では、中央分離帯を切る。</summary>
        /// <param name="mouths">口ごとの道路の種類。</param>
        public static bool CutsMedian(IReadOnlyList<RoadType> mouths)
        {
            // 主の道路の口は2つあるので、もう1本の中央線のある道路が加わると3つになる。
            RoadType[] valid = mouths.Select(StandardRoadTypes.OrMissing).ToArray();
            return valid.Count(HasCenterLine) >= 3
                && valid.Any(type => type.SectionFor(RoadForm.Auto).Bands.Any(band => band.Kind == BandKind.Sidewalk));
        }

        /// <summary>中央線か中央分離帯で、向きが分かれているか。</summary>
        private static bool HasCenterLine(RoadType type)
        {
            RoadSection section = type.SectionFor(RoadForm.Auto);
            return section.Bands.Any(band => band.Kind == BandKind.Median)
                || SectionLayout.Build(section, false).Lines.Any(line => line.Role == LineRole.Center);
        }
    }
}
