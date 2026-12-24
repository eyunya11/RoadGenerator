using System;
using System.Collections.Generic;
using System.Linq;

namespace RoadGenerator.Core
{
    /// <summary>マウスが指している、道路のつかめる所を探す。</summary>
    public static class RoadGripFinder
    {
        private const double PointReach = 1.3;
        private const double Tie = 1e-6;

        /// <summary>見えている面よりこれだけ低いものは、隠れているとみなす。</summary>
        private const double HiddenDepth = 2;

        /// <param name="aim">マウスが指している所。吸い付きの設定は使わない。</param>
        /// <returns>なければ null。</returns>
        public static RoadGrip Find(RoadIndex index, SnapQuery aim, RoadSelection selection)
        {
            bool isOnRoad = index.TryPick(aim.Ray, out RoadHit hit) && hit.Position.Y >= aim.Ground.Y - HiddenDepth;
            double level = isOnRoad ? hit.Position.Y : aim.Ground.Y;

            RoadGrip grip = Nearest(aim, level, FreeGrips(index, selection));
            if (grip != null)
            {
                return grip;
            }

            // 切り離した端は、相手の端と重なっている。選んでいるほうを先に見る。
            grip = Nearest(aim, level, index.Network.Roads.SelectMany(road => PointGrips(index.Network, road))
                .OrderByDescending(point => selection.Points.Contains(point.Point)));
            if (grip != null)
            {
                return grip.Kind == GripKind.End ? OnNearestRoad(index, aim, grip, isOnRoad ? hit : (RoadHit?)null) : grip;
            }

            return isOnRoad ? OnSurface(index, hit) : null;
        }

        /// <summary>道路の端と角。細かく直す角を1つだけ選んでいれば、その制御点も入る。印を描くために使う。</summary>
        public static IReadOnlyList<RoadGrip> GripsOf(RoadIndex index, int roadId, RoadSelection selection)
        {
            Road road = index.Network.FindRoad(roadId);
            return road == null
                ? Array.Empty<RoadGrip>()
                : PointGrips(index.Network, road)
                    .Concat(FreeGrips(index, selection).Where(grip => grip.RoadId == roadId)).ToArray();
        }

        /// <summary>つかんで動かしたあとの、道路の端と角。制御点をつかんでいれば、制御点も入る。</summary>
        public static IReadOnlyList<RoadGrip> GripsOf(EditPreview preview, RoadGrip grip)
        {
            Road road = preview.Network.FindRoad(grip.RoadId);
            if (road == null)
            {
                return Array.Empty<RoadGrip>();
            }

            IEnumerable<RoadGrip> grips = PointGrips(preview.Network, road);
            return (grip.Kind >= GripKind.FreeStart && preview.RoadId == road.Id
                ? grips.Concat(FreeGrips(road, grip.Point, preview.Shape))
                : grips).ToArray();
        }

        /// <summary>道路の端と角。始点から並べる。</summary>
        private static IEnumerable<RoadGrip> PointGrips(RoadNetwork network, Road road)
        {
            RoadNode start = network.FindNode(road.StartNodeId);
            RoadNode end = network.FindNode(road.EndNodeId);
            if (start == null || end == null)
            {
                yield break;
            }

            yield return new RoadGrip(GripKind.End, road.Id, RoadPointId.Node(start.Id), 0, start.Position);
            for (int i = 0; i < road.Corners.Count; i++)
            {
                yield return new RoadGrip(
                    GripKind.Corner, road.Id, RoadPointId.Corner(road.Id, i), i, road.Corners[i].Position);
            }

            yield return new RoadGrip(GripKind.End, road.Id, RoadPointId.Node(end.Id), 0, end.Position);
        }

        private static IEnumerable<RoadGrip> FreeGrips(RoadIndex index, RoadSelection selection)
        {
            RoadPointId point = selection.Count == 1 ? selection.Points.FirstOrDefault() : default;
            Road road = index.Network.FindRoad(point.RoadId);
            return road != null && point.CornerIndex < road.Corners.Count
                && road.Corners[point.CornerIndex].Mode == CornerMode.Free
                ? FreeGrips(road, point, index.Shape(road.Id))
                : Array.Empty<RoadGrip>();
        }

        private static IEnumerable<RoadGrip> FreeGrips(Road road, RoadPointId point, RoadShape shape)
        {
            RoadCorner corner = road.Corners[point.CornerIndex];
            SolvedCorner solved = shape?.Plan.Corners.FirstOrDefault(item => item.Index == point.CornerIndex);
            if (solved == null || solved.IsFolded || solved.StartLength <= 0)
            {
                return Array.Empty<RoadGrip>();
            }

            Vec2 before = shape.Plan.PointAt(solved.StartDistance).Direction;
            Vec2 after = shape.Plan.PointAt(solved.EndDistance).Direction;
            return new[]
            {
                Create(GripKind.FreeStart, before * -solved.StartLength, HeightAt(solved.StartDistance)),
                Create(GripKind.FreeStartHandle, before * -solved.StartHandle, corner.Position.Y),
                Create(GripKind.FreeEndHandle, after * solved.EndHandle, corner.Position.Y),
                Create(GripKind.FreeEnd, after * solved.EndLength, HeightAt(solved.EndDistance)),
            };

            double HeightAt(double distance) => shape.PointAt(distance).Position.Y;

            RoadGrip Create(GripKind kind, Vec2 offset, double height) => new RoadGrip(
                kind, road.Id, point, point.CornerIndex, new Vec3(solved.Position + offset, height));
        }

        /// <summary>光線にいちばん近いもの。同じ近さなら手前のもの。</summary>
        /// <param name="level">見えている面の高さ。</param>
        private static RoadGrip Nearest(SnapQuery aim, double level, IEnumerable<RoadGrip> grips)
        {
            RoadGrip best = null;
            double bestGap = double.PositiveInfinity;
            double bestDepth = double.PositiveInfinity;
            foreach (RoadGrip grip in grips)
            {
                double gap = aim.Ray.GapTo(grip.Position);
                double depth = aim.Ray.DistanceTo(grip.Position);
                bool isInReach = grip.Position.Y >= level - HiddenDepth && gap <= aim.ReachAt(depth) * PointReach;
                if (isInReach && (gap < bestGap - Tie || (gap <= bestGap + Tie && depth < bestDepth - Tie)))
                {
                    best = grip;
                    bestGap = gap;
                    bestDepth = depth;
                }
            }

            return best;
        }

        /// <summary>何本かが共有する端を、マウスにいちばん近い道路のものにする。</summary>
        private static RoadGrip OnNearestRoad(RoadIndex index, SnapQuery aim, RoadGrip grip, RoadHit? hit)
        {
            Vec2 mouse = aim.Ray.PointAt(hit?.RayDistance ?? aim.Ray.DistanceTo(grip.Position)).Plan;
            int roadId = index.Network.Roads
                .Where(road => road.Uses(grip.Point.NodeId) && index.Shape(road.Id) != null)
                .OrderBy(road => index.Shape(road.Id).Plan.Nearest(mouse).Gap).ThenBy(road => road.Id)
                .Select(road => road.Id).DefaultIfEmpty(grip.RoadId).First();
            return new RoadGrip(grip.Kind, roadId, grip.Point, grip.CornerIndex, grip.Position);
        }

        private static RoadGrip OnSurface(RoadIndex index, RoadHit hit)
        {
            Road road = index.Network.FindRoad(hit.RoadId);
            IReadOnlyList<SolvedCorner> corners = index.Shape(hit.RoadId).Plan.Corners;
            SolvedCorner curve = corners.FirstOrDefault(corner =>
                corner.StartDistance < hit.Distance && hit.Distance < corner.EndDistance);
            if (curve == null)
            {
                // 同じ場所に続く角は形に出てこないので、次の角の番号から決める。
                SolvedCorner next = corners.FirstOrDefault(corner => corner.StartDistance >= hit.Distance);
                return new RoadGrip(
                    GripKind.Line, road.Id, default, next?.Index ?? road.Corners.Count, hit.Position);
            }

            // 細かく直した角の形は、半径では決まらない。
            RoadCorner source = road.Corners[curve.Index];
            RoadPointId point = RoadPointId.Corner(road.Id, curve.Index);
            return source.Mode == CornerMode.Free
                ? new RoadGrip(GripKind.Corner, road.Id, point, curve.Index, source.Position)
                : new RoadGrip(GripKind.Curve, road.Id, point, curve.Index, hit.Position);
        }
    }
}
