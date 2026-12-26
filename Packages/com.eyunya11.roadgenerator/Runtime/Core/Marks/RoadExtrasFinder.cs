using System;
using System.Collections.Generic;
using System.Linq;

namespace RoadGenerator.Core
{
    /// <summary>交差点と、途中の横断歩道から、1本の道路への注文を集める。</summary>
    internal static class RoadExtrasFinder
    {
        private const double DashLength = RoadMeshChunkBuilder.DashLength;

        public static RoadExtras Find(RoadIndex index, int roadId)
        {
            JunctionRoad road = index.JunctionCache.FindRoad(roadId);
            if (road == null)
            {
                return RoadExtras.None;
            }

            IReadOnlyList<RoadGap> gaps = index.GapsOf(roadId);
            IReadOnlyList<PlacedCrosswalk> crosswalks = PlacedCrosswalk.FindOn(index.Network, road, gaps);
            PlacedCrosswalk[] visible = crosswalks.Where(crosswalk => crosswalk.IsVisible).ToArray();
            IReadOnlyList<Junction> junctions = index.JunctionsOf(roadId);
            return new RoadExtras(
                gaps, visible.SelectMany(crosswalk => crosswalk.CreateMarks(road)).ToArray(),
                junctions.SelectMany(junction => junction.Mouths).Where(mouth => mouth.RoadId == roadId)
                    .SelectMany(mouth => TextsAt(road.Shape, mouth.Layout)).ToArray(),
                crosswalks, FindShortDashes(road, junctions, visible));
        }

        /// <summary>口の「止まれ」の文字。入る車線ごとに書く。</summary>
        public static IEnumerable<RoadMark> TextsAt(RoadShape shape, MouthLayout layout) =>
            layout.TextStart == null ? Enumerable.Empty<RoadMark>() : layout.EntryLanes.SelectMany(
                lane => StopText.Create(shape, layout.TextStart.Value, layout.Sign, (lane.Left + lane.Right) / 2));

        /// <summary>交差点か横断歩道で切れて、短くなった破線を探す。</summary>
        private static IReadOnlyList<(double Start, double End)> FindShortDashes(
            JunctionRoad road, IReadOnlyList<Junction> junctions, IEnumerable<PlacedCrosswalk> crosswalks)
        {
            List<(double Start, double End)> breaks =
                crosswalks.Select(crosswalk => (crosswalk.ClearStart, crosswalk.ClearEnd)).ToList();
            foreach (JunctionOutline outline in junctions.Select(junction => junction.Outline))
            {
                foreach (JunctionArm mouth in outline.Mouths.Where(mouth => mouth.Road.Id == road.Id))
                {
                    // 線が終わる所より交差点側は、道路のメッシュにないので、少しだけ切っておけば足りる。
                    if (JunctionLines.BreakAt(outline, mouth) is double end)
                    {
                        double inside = end - mouth.Sign * RoadSampler.SameDistance * 2;
                        breaks.Add((Math.Min(end, inside), Math.Max(end, inside)));
                    }
                }
            }

            var dashes = new List<(double Start, double End)>();
            foreach ((double start, double end) in breaks)
            {
                AddDashAt(start);
                AddDashAt(end);
            }

            return LinePath.Subtract(dashes.Distinct(), breaks)
                .Where(dash => dash.End - dash.Start < LinePath.ShortestDash).OrderBy(dash => dash.Start).ToArray();

            void AddDashAt(double distance)
            {
                double start = Math.Floor(distance / (2 * DashLength)) * 2 * DashLength;
                if (distance < start + DashLength)
                {
                    dashes.Add((start, start + DashLength));
                }
            }
        }
    }
}
