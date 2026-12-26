using System;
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

            return !MarkSizes.HasCenterLine(SectionLayout.Build(valid.SectionFor(RoadForm.Auto), false)) ? 4 : valid.DesignSpeed >= SpeedOfSecondClass ? 2 : 3;
        }

        /// <summary>角を斜めに切り取る長さ（m）。</summary>
        public static double CornerLength(int firstClass, int secondClass) =>
            Lengths[Math.Max(firstClass, secondClass) - 1];
    }
}
