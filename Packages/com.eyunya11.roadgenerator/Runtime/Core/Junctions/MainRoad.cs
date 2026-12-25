using System.Linq;

namespace RoadGenerator.Core
{
    /// <summary>交わる2本のうち、どちらが主の道路か。</summary>
    internal static class MainRoad
    {
        private const double SameWidth = 0.01;

        /// <summary>車道の広いほう。同じ広さなら、先に引いたほう。自分自身と交わるなら、始点に近いほう。</summary>
        public static bool IsFirstMain(RoadNetwork network, RoadCrossing crossing, IRoadTypeSource types)
        {
            double first = WidthOf(network, crossing.FirstRoadId, types);
            double second = WidthOf(network, crossing.SecondRoadId, types);
            if (first > second + SameWidth || second > first + SameWidth)
            {
                return first > second;
            }

            return crossing.FirstRoadId != crossing.SecondRoadId
                ? crossing.FirstRoadId < crossing.SecondRoadId
                : crossing.FirstDistance <= crossing.SecondDistance;
        }

        /// <summary>車道の幅。路肩と中央分離帯を含む。</summary>
        public static double WidthOf(RoadType type) =>
            type.SectionFor(RoadForm.Auto).Bands.Where(SectionLayout.IsCarriageway).Sum(band => band.Width);

        private static double WidthOf(RoadNetwork network, int roadId, IRoadTypeSource types) =>
            WidthOf(StandardRoadTypes.OrMissing(types.Find(network.FindRoad(roadId).TypeId)));
    }
}
