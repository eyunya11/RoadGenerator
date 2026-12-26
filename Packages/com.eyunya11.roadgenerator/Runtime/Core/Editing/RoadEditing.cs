using System;
using System.Collections.Generic;
using System.Linq;

namespace RoadGenerator.Core
{
    /// <summary>
    /// 引いたあとの道路を直す。決める前の <see cref="Preview"/> と本番で、同じ操作を使う。
    /// いくつかの編集を続けるので、途中で断ると半端に変わる。先に <see cref="Preview"/> で成功を確かめる。
    /// </summary>
    public static class RoadEditing
    {
        private const double SamePoint = 0.01;
        private const double SameHeight = 0.01;
        private const double FlatTurn = 0.5 * Math.PI / 180;

        /// <summary>この割合まで広げたら、「いつも最大」に戻す。</summary>
        private const double AlmostLargest = 0.97;

        private const double RoughFrom = 100;
        private const double ShortestFreeCurve = 0.5;

        /// <summary>つかんだ所を動かす。選んだものがいくつかあり、その1つをつかんだときは、すべてを同じだけ動かす。</summary>
        /// <param name="to">つかんだ所の行き先。</param>
        /// <param name="isFine">半径を、きりのよい数に丸めない。</param>
        public static EditResult Drag(
            RoadNetworkEditor editor, RoadGrip grip, RoadSelection selection, Vec3 to, bool isFine)
        {
            Vec3 offset = to - grip.Position;
            if (IsGroup(editor.Network, grip, selection))
            {
                return editor.MovePoints(selection.AllPoints(editor.Network), offset);
            }

            switch (grip.Kind)
            {
                case GripKind.End:
                    return MoveEnd(editor, grip, offset);
                case GripKind.Line:
                    return Bend(editor, grip, to);
                case GripKind.Corner:
                    return MoveCorner(editor, grip, to);
                case GripKind.Curve:
                    return ChangeRadius(editor, grip, offset, isFine);
                default:
                    return MoveHandle(editor, grip, to);
            }
        }

        /// <summary>つかんで動かすと、選んだものがまとめて動くか。</summary>
        public static bool IsGroup(RoadNetwork network, RoadGrip grip, RoadSelection selection) =>
            selection.Count > 1 && selection.Contains(network, grip);

        /// <summary>選んだ端と角の高さを変える。道路の途中に付いた端の高さは、付いている道路で決まる。</summary>
        /// <returns>高さを変えられる点が1つもなければ <see cref="EditError.NotFound"/>。</returns>
        public static EditResult Lift(RoadNetworkEditor editor, RoadSelection selection, double height)
        {
            IReadOnlyCollection<RoadPointId> points = selection.AllPoints(editor.Network);
            return points.All(point => point.IsNode && editor.Network.FindNode(point.NodeId)?.OnRoadId > 0)
                ? EditResult.Failed(EditError.NotFound)
                : editor.MovePoints(points, new Vec3(0, height, 0));
        }

        /// <summary>選んだ道路と角を消す。端だけは消せない。</summary>
        /// <returns>消すものがなければ <see cref="EditError.NotFound"/>。</returns>
        public static EditResult Delete(RoadNetworkEditor editor, RoadSelection selection)
        {
            RoadPointId[] corners = selection.Points
                .Where(point => !point.IsNode && !selection.RoadIds.Contains(point.RoadId)).ToArray();
            EditResult result = corners.Length > 0 ? RemoveCorners(editor, corners) : null;
            return result != null && (!result.Success || selection.RoadIds.Count == 0)
                ? result
                : RemoveRoads(editor, selection.RoadIds);
        }

        // ここから下のまとめて直す操作は、直すものがなければ EditError.NotFound を返す。
        public static EditResult RemoveRoads(RoadNetworkEditor editor, IEnumerable<int> roadIds) =>
            Each(roadIds, editor.RemoveRoad);

        /// <param name="corners">端が入っていれば <see cref="EditError.NotFound"/>。</param>
        public static EditResult RemoveCorners(RoadNetworkEditor editor, IEnumerable<RoadPointId> corners) =>
            // 先に消した角の分だけ番号がずれないように、後ろから消す。
            Each(
                corners.OrderByDescending(corner => corner.CornerIndex),
                corner => editor.RemoveCorner(corner.RoadId, corner.CornerIndex));

        public static EditResult SetType(RoadNetworkEditor editor, IEnumerable<int> roadIds, string typeId) =>
            Each(roadIds, id => editor.SetType(id, typeId));

        /// <summary>道路の始点と終点を入れ替え、片側だけの歩道などを反対側へ移す。</summary>
        public static EditResult Reverse(RoadNetworkEditor editor, IEnumerable<int> roadIds) =>
            Each(roadIds, editor.Reverse);

        /// <param name="radius">null なら「いつも最大」。</param>
        public static EditResult SetRadius(
            RoadNetworkEditor editor, IEnumerable<RoadPointId> corners, double? radius) =>
            radius is double value && !(value > 0 && Vec3.IsNumber(value))
                ? EditResult.Failed(EditError.NotFinite)
                : Each(corners, point => ChangeCorner(editor, point, corner =>
                {
                    corner.Mode = radius == null ? CornerMode.Largest : CornerMode.Fixed;
                    corner.Radius = radius ?? corner.Radius;
                    return true;
                }));

        /// <summary>カーブを、制御点で細かく直せるようにする。形は変わらない。</summary>
        /// <returns>直せるカーブがない角では <see cref="EditError.NotFound"/>。</returns>
        public static EditResult BeginFree(RoadNetworkEditor editor, RoadPointId corner)
        {
            Road road = editor.Network.FindRoad(corner.RoadId);
            RoadShape shape = road == null ? null : RoadShapeBuilder.Build(editor.Network, road, editor.Types);
            SolvedCorner solved = shape?.Plan.Corners.FirstOrDefault(item => item.Index == corner.CornerIndex);
            return solved == null || corner.IsNode
                ? EditResult.Failed(EditError.NotFound)
                : ChangeCorner(editor, corner, changed => FreeCorner.Begin(changed, solved));
        }

        /// <summary>制御点をやめ、細かく直す前の決め方に戻す。</summary>
        public static EditResult EndFree(RoadNetworkEditor editor, RoadPointId corner) =>
            ChangeCorner(editor, corner, changed =>
            {
                bool isFree = changed.Mode == CornerMode.Free;
                FreeCorner.End(changed);
                return isFree;
            });

        /// <summary>交差点の種類を変える。自動に戻すときは、まとまっている場所すべてを戻す。</summary>
        public static EditResult SetControl(RoadNetworkEditor editor, Junction junction, JunctionControl control) =>
            Each(
                control == JunctionControl.Auto ? junction.PlaceIds : new[] { junction.Id },
                id => editor.SetJunctionControl(id, control));

        /// <summary>信号の形と秒数を変える。空にするときは、まとまっている場所すべてを空にする。</summary>
        public static EditResult SetSignal(RoadNetworkEditor editor, Junction junction, SignalEdit signal) =>
            Each(
                signal.IsEmpty ? junction.PlaceIds : new[] { junction.Id }, id => editor.SetSignal(id, signal));

        /// <summary>口の設備を1種類だけ変える。ほかの種類の変更は残す。</summary>
        public static EditResult SetEquipment(
            RoadNetworkEditor editor, IEnumerable<JunctionMouth> mouths, EquipmentKind kind, EquipmentChoice choice) =>
            editor.SetMouths(mouths.SelectMany(mouth =>
            {
                MouthEdit edit = mouth.Edit?.Clone()
                    ?? new MouthEdit { RoadId = mouth.RoadId, LeavesForward = mouth.LeavesForward };
                edit.Choose(kind, choice);

                // 同じ場所の番号に、前の変更が別々に残っていることがあるので、どれも同じにする。
                return mouth.PlaceIds.Select(id => (id, edit));
            }).ToArray());

        /// <summary>道路の途中のそこに、横断歩道を足せるか。</summary>
        /// <param name="ignoresOthers">ほかの横断歩道を、ないものとするか。</param>
        public static bool CanAddCrosswalk(
            RoadIndex index, int roadId, double distance, bool ignoresOthers = false) =>
            CrosswalkPlacer.Create(index, roadId, 0)?.Fits(distance, ignoresOthers) == true;

        /// <summary>横断歩道を動かせる所のうち、いちばん近い所。なければ null。</summary>
        /// <param name="distance">動かしたい所の、道路の始点からの距離。</param>
        public static double? NearestCrosswalk(RoadIndex index, int roadId, double distance, int crosswalkId) =>
            CrosswalkPlacer.Create(index, roadId, crosswalkId)?.Nearest(distance);

        /// <summary>写しに操作したできあがりを調べる。元の道路網は変えない。</summary>
        public static EditPreview Preview(
            RoadNetwork network, IRoadTypeSource types, Func<RoadNetworkEditor, EditResult> edit)
        {
            RoadNetwork edited = network.Clone();
            var editor = new RoadNetworkEditor(edited, types);
            EditResult result = edit(editor);
            if (!result.Success)
            {
                return new EditPreview(network.Clone(), result, Array.Empty<int>(), Array.Empty<PlacedWarning>());
            }

            var index = new RoadIndex(edited, types);
            return new EditPreview(
                edited, result, editor.ChangedRoadIds, PlacedWarning.Find(index, editor.ChangedRoadIds),
                editor.ChangedRoadIds.Contains(result.RoadId) ? index.Shape(result.RoadId) : null);
        }

        /// <summary>順に直し、断られたらそこでやめる。</summary>
        private static EditResult Each<T>(IEnumerable<T> items, Func<T, EditResult> edit)
        {
            EditResult result = EditResult.Failed(EditError.NotFound);
            foreach (T item in items.ToArray())
            {
                result = edit(item);
                if (!result.Success)
                {
                    break;
                }
            }

            return result;
        }

        /// <param name="change">渡した写しを直す。直せなければ false。</param>
        private static EditResult ChangeCorner(
            RoadNetworkEditor editor, RoadPointId point, Func<RoadCorner, bool> change)
        {
            Road road = point.IsNode ? null : editor.Network.FindRoad(point.RoadId);
            RoadCorner corner = road != null && point.CornerIndex < road.Corners.Count
                ? road.Corners[point.CornerIndex].Clone()
                : null;
            return corner != null && change(corner)
                ? editor.SetCorner(point.RoadId, point.CornerIndex, corner)
                : EditResult.Failed(EditError.NotFound);
        }

        private static EditResult MoveEnd(RoadNetworkEditor editor, RoadGrip grip, Vec3 offset)
        {
            EditResult moved = editor.MovePoints(new[] { grip.Point }, offset);
            if (!moved.Success)
            {
                return moved;
            }

            EditResult joined = editor.JoinEnd(grip.Point.NodeId);
            return EditResult.Done(joined.RoadId != 0 ? joined.RoadId : grip.RoadId, editor.ChangedRoadIds);
        }

        private static EditResult Bend(RoadNetworkEditor editor, RoadGrip grip, Vec3 to)
        {
            Road road = editor.Network.FindRoad(grip.RoadId);
            if (road == null)
            {
                return EditResult.Failed(EditError.NotFound);
            }

            (Vec3 before, Vec3 after) = Neighbours(editor.Network, road, grip.CornerIndex, grip.CornerIndex);
            return IsStraight(before, to, after)
                ? EditResult.Done(road.Id, Array.Empty<int>())
                : editor.AddCorner(road.Id, grip.CornerIndex, new Vec3(to.Plan, to.Y + ToBend(editor, road, grip)));
        }

        /// <summary>
        /// つかんだ所の路面から、丸める前の坂までの高さ。角はこの坂の上に置く。
        /// 丸めた路面の高さで置くと、すぐ隣に残る折れ点との間に段ができる。
        /// </summary>
        private static double ToBend(RoadNetworkEditor editor, Road road, RoadGrip grip)
        {
            RoadShape shape = RoadShapeBuilder.Build(editor.Network, road, editor.Types);
            var place = new RoadNode();
            return shape != null && RoadLocator.TryPlace(place, road, shape, grip.Position, null)
                ? new HeightLine(shape.Heights.Points.Select(point => (point.Distance, point.Height))).At(place.OnRoadDistance) - place.Position.Y
                : 0;
        }

        private static EditResult MoveCorner(RoadNetworkEditor editor, RoadGrip grip, Vec3 to)
        {
            Road road = editor.Network.FindRoad(grip.RoadId);
            if (road == null || grip.CornerIndex >= road.Corners.Count)
            {
                return EditResult.Failed(EditError.NotFound);
            }

            (Vec3 before, Vec3 after) = Neighbours(editor.Network, road, grip.CornerIndex, grip.CornerIndex + 1);
            return IsStraight(before, to, after) && IsOnSlope(before, to, after)
                ? editor.RemoveCorner(road.Id, grip.CornerIndex)
                : editor.MoveCorner(road.Id, grip.CornerIndex, to);
        }

        private static EditResult ChangeRadius(RoadNetworkEditor editor, RoadGrip grip, Vec3 offset, bool isFine)
        {
            if (!TryFindCorner(editor, grip, out RoadCorner corner, out SolvedCorner solved, out RoadShape shape))
            {
                return EditResult.Failed(EditError.NotFound);
            }

            Vec2 toMiddle = shape.Plan.PointAt(solved.MiddleDistance).Position - solved.Position;
            double gap = toMiddle.Length + Vec2.Dot(offset.Plan, toMiddle.Normalized());
            double turn = Math.Min(Math.Abs(solved.Turn), PlanSolver.SharpestTurn);
            double radius = gap / (1 / Math.Cos(turn / 2) - 1);
            if (radius >= solved.LargestRadius * AlmostLargest)
            {
                corner.Mode = CornerMode.Largest;
            }
            else
            {
                double step = isFine ? 0.1 : radius < RoughFrom ? 1 : 5;
                corner.Mode = CornerMode.Fixed;
                corner.Radius = Math.Max(solved.SmallestRadius, Math.Round(radius / step) * step);
            }

            return editor.SetCorner(grip.RoadId, grip.CornerIndex, corner);
        }

        /// <summary>制御点を、角と前後の点を結ぶ直線に沿って動かす。</summary>
        private static EditResult MoveHandle(RoadNetworkEditor editor, RoadGrip grip, Vec3 to)
        {
            if (!TryFindCorner(editor, grip, out RoadCorner corner, out SolvedCorner solved, out _))
            {
                return EditResult.Failed(EditError.NotFound);
            }

            Road road = editor.Network.FindRoad(grip.RoadId);
            (Vec3 before, Vec3 after) = Neighbours(editor.Network, road, grip.CornerIndex, grip.CornerIndex + 1);
            bool isStart = grip.Kind == GripKind.FreeStart || grip.Kind == GripKind.FreeStartHandle;
            Vec2 leg = (isStart ? before : after).Plan - solved.Position;
            double along = Vec2.Dot(to.Plan - solved.Position, leg.Normalized());

            // 使える長さに縮んでいることがあるので、見えている形から始める。
            double length = isStart ? solved.StartLength : solved.EndLength;
            double handle = isStart ? solved.StartHandle : solved.EndHandle;
            if (grip.Kind == GripKind.FreeStart || grip.Kind == GripKind.FreeEnd)
            {
                double moved = Math.Max(ShortestFreeCurve, Math.Min(leg.Length, along));
                handle *= moved / length;
                length = moved;
            }
            else
            {
                handle = Math.Max(0, Math.Min(length * PlanSolver.FarthestHandleShare(solved.Turn), along));
            }

            if (isStart)
            {
                corner.StartLength = length;
                corner.StartHandle = handle;
            }
            else
            {
                corner.EndLength = length;
                corner.EndHandle = handle;
            }

            return editor.SetCorner(grip.RoadId, grip.CornerIndex, corner);
        }

        /// <param name="corner">角の写し。</param>
        private static bool TryFindCorner(
            RoadNetworkEditor editor, RoadGrip grip, out RoadCorner corner, out SolvedCorner solved, out RoadShape shape)
        {
            Road road = editor.Network.FindRoad(grip.RoadId);
            shape = road == null ? null : RoadShapeBuilder.Build(editor.Network, road, editor.Types);
            solved = shape?.Plan.Corners.FirstOrDefault(item => item.Index == grip.CornerIndex);
            corner = solved == null ? null : road.Corners[grip.CornerIndex].Clone();
            return solved != null && solved.StartLength > 0;
        }

        /// <summary>角の並びの、<paramref name="index"/> の前と、<paramref name="next"/> にある点。はみ出したら道路の端。</summary>
        private static (Vec3 Before, Vec3 After) Neighbours(RoadNetwork network, Road road, int index, int next) => (
            index > 0 ? road.Corners[index - 1].Position : network.FindNode(road.StartNodeId).Position,
            next < road.Corners.Count ? road.Corners[next].Position : network.FindNode(road.EndNodeId).Position);

        /// <summary>角を置いても曲がらないか。隣の点と重なる角も、曲がらないとみなす。</summary>
        private static bool IsStraight(Vec3 before, Vec3 corner, Vec3 after)
        {
            Vec2 a = corner.Plan - before.Plan;
            Vec2 b = after.Plan - corner.Plan;
            return a.Length <= SamePoint || b.Length <= SamePoint
                || Math.Abs(Math.Atan2(Vec2.Cross(a, b), Vec2.Dot(a, b))) < FlatTurn;
        }

        /// <summary>角の高さが、前後を結ぶ坂の上にあるか。</summary>
        private static bool IsOnSlope(Vec3 before, Vec3 corner, Vec3 after)
        {
            double first = (corner.Plan - before.Plan).Length;
            double whole = first + (after.Plan - corner.Plan).Length;
            double height = whole > 0 ? before.Y + (after.Y - before.Y) * first / whole : before.Y;
            return Math.Abs(corner.Y - height) <= SameHeight;
        }
    }
}
