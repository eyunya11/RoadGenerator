using System;
using System.Collections.Generic;
using System.Linq;
using RoadGenerator.Core;

namespace RoadGenerator.UnityEditorTools
{
    /// <summary>交差点か重なりの上で右クリックしたときの、メニューの項目。</summary>
    internal static class JunctionMenu
    {
        public const string AddOverlaps = "重なりを交差点にする";

        /// <param name="roadId">右クリックした道路。</param>
        /// <param name="place">右クリックした、路面の上の位置。</param>
        /// <param name="run">Ctrl+Zで戻せる形で編集する。1つ目は、元に戻す操作の名前。</param>
        public static IEnumerable<RoadMenuItem> Items(
            RoadIndex index, int roadId, Vec3 place, Action<string, Func<RoadNetworkEditor, EditResult>> run)
        {
            RoadShape shape = index.Shape(roadId);
            if (shape == null)
            {
                yield break;
            }

            double distance = shape.Plan.Nearest(place.Plan).Distance;
            Junction junction = index.JunctionsOf(roadId).FirstOrDefault(item => item.Gaps.Any(gap =>
                gap.RoadId == roadId && gap.Gap.Start <= distance && distance <= gap.Gap.End));
            if (junction != null)
            {
                RoadCrossing crossing = index.Network.Crossings.Where(item => junction.PlaceIds.Contains(item.Id))
                    .OrderBy(item => (item.Position - place).Length).FirstOrDefault();
                yield return crossing != null
                    ? Ignore("交差点にしない", crossing.Id, true)
                    : new RoadMenuItem("交差点にしない（道路の端がつながっているため）", () => { }, isEnabled: false);
            }

            RoadCrossing ignored = index.Network.Crossings
                .Where(item => item.IsIgnored && item.Kind == CrossingKind.Junction
                    && IsOnBoth(item.FirstRoadId, item.SecondRoadId))
                .OrderBy(item => (item.Position - place).Length).FirstOrDefault();
            if (ignored != null)
            {
                yield return Ignore("交差点にする", ignored.Id, false);
            }

            RoadOverlap overlap = index.Overlaps
                .Where(item => IsOnBoth(item.FirstRoadId, item.SecondRoadId))
                .OrderBy(item => (item.Meeting.Position - place.Plan).Length).FirstOrDefault();
            if (overlap != null)
            {
                yield return new RoadMenuItem(
                    AddOverlaps, () => run(AddOverlaps, editor => editor.AddCrossing(overlap)));
            }

            RoadMenuItem Ignore(string name, int id, bool isIgnored) => new RoadMenuItem(
                name, () => run(name, editor => editor.SetCrossingIgnored(id, isIgnored)));

            bool IsOnBoth(int first, int second) => (first == roadId || second == roadId)
                && new[] { first, second }.All(id =>
                    index.Shape(id)?.Plan.Nearest(place.Plan).Gap <= index.HalfWidth(id));
        }
    }
}
