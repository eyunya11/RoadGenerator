using System.Collections.Generic;
using System.Linq;

namespace RoadGenerator.Core
{
    /// <summary>最初から用意してある道路の種類。</summary>
    public static class StandardRoadTypes
    {
        /// <summary>呼ぶたびに新しく作るので、書き換えてもほかに影響しない。</summary>
        public static IReadOnlyList<RoadType> All => new[]
        {
            Create(
                "city-avenue", "都会の大通り", 60,
                Band(BandKind.Sidewalk, 3.5), Band(BandKind.Shoulder, 0.5), Forward(3.25), Forward(3.25),
                Band(BandKind.Median, 1.5),
                Backward(3.25), Backward(3.25), Band(BandKind.Shoulder, 0.5), Band(BandKind.Sidewalk, 3.5)),
            Create(
                "city-two-lane", "街の2車線", 40,
                Band(BandKind.Sidewalk, 2), Band(BandKind.Shoulder, 0.5), Forward(3),
                Backward(3), Band(BandKind.Shoulder, 0.5), Band(BandKind.Sidewalk, 2)),
            Create("residential", "住宅街の道", 20, BothWays(4)),
            Create(
                "rural-two-lane", "田舎の2車線", 50,
                Band(BandKind.Shoulder, 0.75), Forward(2.75), Backward(2.75), Band(BandKind.Shoulder, 0.75)),
            Create("rural-narrow", "田舎の細い道", 20, BothWays(3)),
        };

        /// <summary>種類が見つからない道路に使う、代わりの種類。</summary>
        public static RoadType Missing => Create("", "見つからない種類", 20, BothWays(4));

        /// <summary>使えない種類なら、代わりの種類を返す。</summary>
        internal static RoadType OrMissing(RoadType type) => type != null && type.IsValid ? type : Missing;

        private static RoadType Create(string id, string name, int speed, params SectionBand[] bands) => new RoadType
        {
            Id = id,
            Name = name,
            DesignSpeed = speed,
            Ground = new RoadSection { Bands = bands.ToList() },
        };

        private static SectionBand Band(BandKind kind, double width) => new SectionBand { Kind = kind, Width = width };

        private static SectionBand Forward(double width) => Lane(width, LaneDirection.Forward);

        private static SectionBand Backward(double width) => Lane(width, LaneDirection.Backward);

        private static SectionBand BothWays(double width) => Lane(width, LaneDirection.Both);

        private static SectionBand Lane(double width, LaneDirection direction) =>
            new SectionBand { Kind = BandKind.Lane, Width = width, Direction = direction };
    }
}
