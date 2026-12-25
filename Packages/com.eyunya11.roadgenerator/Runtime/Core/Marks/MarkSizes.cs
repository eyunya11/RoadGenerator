using System.Linq;

namespace RoadGenerator.Core
{
    /// <summary>横断歩道と停止線の寸法（m）。出典は docs/claude/road_standards.md。</summary>
    internal static class MarkSizes
    {
        /// <summary>停止線の太さ。</summary>
        public const double StopLine = 0.45;

        /// <summary>停止線と、横断歩道か交わる道路との間。</summary>
        public const double StopLineGap = 2;

        private const double CrosswalkWidth = 4;
        private const double NarrowCrosswalkWidth = 3;

        /// <summary>横断歩道の幅。中央線のない道路では狭くする。</summary>
        public static double CrosswalkWidthOn(SectionLayout layout) =>
            HasCenterLine(layout) ? CrosswalkWidth : NarrowCrosswalkWidth;

        /// <summary>中央線か中央分離帯で、向きが分かれているか。</summary>
        public static bool HasCenterLine(SectionLayout layout) =>
            layout.Median != null || layout.Lines.Any(line => line.Role == LineRole.Center);
    }
}
