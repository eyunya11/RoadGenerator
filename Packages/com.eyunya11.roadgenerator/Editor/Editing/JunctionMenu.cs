using System;
using System.Collections.Generic;
using System.Linq;
using RoadGenerator.Core;

namespace RoadGenerator.UnityEditorTools
{
    /// <summary>交差点、重なり、道路の途中の横断歩道についての、右クリックのメニューの項目。</summary>
    internal static class JunctionMenu
    {
        public const string AddOverlaps = "重なりを交差点にする";
        private const string AddCrosswalk = "横断歩道を付ける";
        private const string RemoveCrosswalk = "横断歩道を消す";
        private const string AddButton = "押しボタン式の信号を付ける";
        private const string RemoveButton = "押しボタン式の信号を外す";

        /// <param name="roadId">右クリックした道路。</param>
        /// <param name="place">右クリックした、路面の上の位置。</param>
        /// <param name="run">Ctrl+Zで戻せる形で編集する。1つ目は、元に戻す操作の名前。</param>
        /// <param name="select">設備を変える欄を出す。渡すのは、交差点の中の、点か交わりの番号。</param>
        public static IEnumerable<RoadMenuItem> Items(
            RoadIndex index, int roadId, Vec3 place, Action<string, Func<RoadNetworkEditor, EditResult>> run,
            Action<int> select)
        {
            RoadShape shape = index.Shape(roadId);
            if (shape == null)
            {
                yield break;
            }

            double distance = shape.Plan.Nearest(place.Plan).Distance;
            Junction junction = FindJunction(index, roadId, distance);
            if (junction != null)
            {
                int nearest = junction.PlaceIds.OrderBy(id => (PositionOf(id) - place).Length).First();
                yield return new RoadMenuItem("設備を変える", () => select(nearest));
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

            Vec3 PositionOf(int id) =>
                index.Network.FindCrossing(id)?.Position ?? index.Network.FindNode(id).Position;

            RoadMenuItem Ignore(string name, int id, bool isIgnored) => new RoadMenuItem(
                name, () => run(name, editor => editor.SetCrossingIgnored(id, isIgnored)));

            bool IsOnBoth(int first, int second) => (first == roadId || second == roadId)
                && new[] { first, second }.All(id =>
                    index.Shape(id)?.Plan.Nearest(place.Plan).Gap <= index.HalfWidth(id));
        }

        /// <summary>途中の横断歩道と、その押しボタン式の信号を、付けるか消す項目。交差点の中では空。</summary>
        /// <param name="distance">右クリックした所の、道路の始点からの距離。</param>
        public static IEnumerable<RoadMenuItem> CrosswalkItems(
            RoadIndex index, int roadId, double distance, Action<string, Func<RoadNetworkEditor, EditResult>> run)
        {
            PlacedCrosswalk pointed = index.ExtrasOf(roadId).Crosswalks
                .FirstOrDefault(item => item.ClearStart <= distance && distance <= item.ClearEnd);
            if (pointed != null)
            {
                yield return new RoadMenuItem(
                    RemoveCrosswalk, () => run(RemoveCrosswalk, editor => editor.RemoveCrosswalk(pointed.Id)));
                string button = pointed.HasButton ? RemoveButton : AddButton;
                yield return new RoadMenuItem(
                    button,
                    () => run(button, editor => editor.SetCrosswalkButton(pointed.Id, !pointed.HasButton)));
            }
            else if (FindJunction(index, roadId, distance) == null)
            {
                bool canAdd = RoadEditing.CanAddCrosswalk(index, roadId, distance);
                string reason = canAdd ? ""
                    : RoadEditing.CanAddCrosswalk(index, roadId, distance, true) ? "（ほかの横断歩道に近いため）"
                    : "（交差点か道路の端に近いため）";
                yield return new RoadMenuItem(
                    AddCrosswalk + reason,
                    () => run(AddCrosswalk, editor => editor.AddCrosswalk(roadId, distance)), isEnabled: canAdd);
            }
        }

        private static Junction FindJunction(RoadIndex index, int roadId, double distance) =>
            index.JunctionsOf(roadId).FirstOrDefault(item => item.Gaps.Any(gap =>
                gap.RoadId == roadId && gap.Gap.Start <= distance && distance <= gap.Gap.End));
    }
}
