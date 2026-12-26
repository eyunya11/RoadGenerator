using System;
using System.Collections.Generic;
using System.Linq;

namespace RoadGenerator.Core
{
    /// <summary>道路の途中の横断歩道の、場所を決めたもの。距離は、道路の始点から中心線に沿って測る。</summary>
    public sealed class PlacedCrosswalk
    {
        private PlacedCrosswalk(int id, double start, double end, bool isVisible, bool hasButton)
        {
            Id = id;
            Start = start;
            End = end;
            IsVisible = isVisible;
            HasButton = hasButton;
        }

        public int Id { get; }

        /// <summary>縞の、始点側の端。</summary>
        public double Start { get; }

        /// <summary>縞の、終点側の端。</summary>
        public double End { get; }

        /// <summary>始点側の停止線の、外側の端。</summary>
        public double ClearStart => Start - MarkSizes.StopLineGap - MarkSizes.StopLine;

        /// <summary>終点側の停止線の、外側の端。</summary>
        public double ClearEnd => End + MarkSizes.StopLineGap + MarkSizes.StopLine;

        /// <summary>描くか。交差点の中や道路の端にかかるなら、描かない。</summary>
        public bool IsVisible { get; }

        /// <summary>押しボタン式の信号を付けるか。</summary>
        public bool HasButton { get; }

        /// <summary>この道路の横断歩道。始点から順。</summary>
        internal static IReadOnlyList<PlacedCrosswalk> FindOn(
            RoadNetwork network, JunctionRoad road, IReadOnlyCollection<RoadGap> gaps) =>
            network.Crosswalks.Where(crosswalk => crosswalk.RoadId == road.Id)
                .OrderBy(crosswalk => crosswalk.Distance).Select(crosswalk =>
                {
                    double half = MarkSizes.CrosswalkWidthOn(road.LayoutAt(crosswalk.Distance)) / 2;
                    double start = crosswalk.Distance - half;
                    double end = crosswalk.Distance + half;
                    double margin = MarkSizes.StopLineGap + MarkSizes.StopLine;
                    bool isVisible = start - margin >= 0 && end + margin <= road.Shape.Length
                        && gaps.All(gap => end + margin <= gap.Start || start - margin >= gap.End);
                    return new PlacedCrosswalk(crosswalk.Id, start, end, isVisible, crosswalk.HasButton);
                }).ToArray();

        /// <summary>縞と、両側の停止線。</summary>
        internal IEnumerable<RoadMark> CreateMarks(JunctionRoad road)
        {
            double middle = (Start + End) / 2;
            double half = road.LayoutAt(middle).CarriagewayHalf;
            return CrosswalkMarks.Create(road.Shape, _ => Start, End - Start, half, half)
                .Concat(StopLineMarks.Create(
                    road.Shape, ClearStart, ClearStart + MarkSizes.StopLine, new MouthSection(road, middle, -1).EntryLanes))
                .Concat(StopLineMarks.Create(
                    road.Shape, ClearEnd - MarkSizes.StopLine, ClearEnd, new MouthSection(road, middle, 1).EntryLanes));
        }

        /// <summary>縁石を下げる割合。0で元の高さ、1で下げきる。</summary>
        internal double KerbDropAt(double distance) => Math.Max(
            0, 1 - Math.Max(0, Math.Max(Start - distance, distance - End)) / KerbRamp.Length);
    }
}
