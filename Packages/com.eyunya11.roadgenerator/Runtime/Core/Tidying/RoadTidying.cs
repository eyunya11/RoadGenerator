using System;
using System.Collections.Generic;
using System.Linq;

namespace RoadGenerator.Core
{
    /// <summary>
    /// 引いた道路を、まとめて整える。いくつかの編集を続けるので、途中で断ると半端に変わる。
    /// 先に <see cref="RoadEditing.Preview"/> で成功を確かめる。
    /// </summary>
    public static class RoadTidying
    {
        private const double SamePoint = 0.01;
        private const double AtEdge = 1e-6;

        /// <summary>隣の道路が60度より大きく曲がっていれば、続きとみなさない。</summary>
        private const double SmallestCosine = 0.5;

        /// <summary>区間をまっすぐにする。途中の角を消し、途中の端は、両端を結ぶ直線の上へ移す。高さも直線にする。</summary>
        /// <returns>区間の端が区間の中の道路に付いていれば <see cref="EditError.AttachedEnd"/>。</returns>
        public static EditResult Straighten(RoadNetworkEditor editor, RoadPath path)
        {
            RoadNetwork network = editor.Network;
            if (path.EndsOnItself(network))
            {
                return EditResult.Failed(EditError.AttachedEnd);
            }

            (Vec3 from, Vec3 to) = EndsOf(network, path);
            var nodes = new Dictionary<int, Vec3>();
            var flattened = new Dictionary<int, RoadLine>();
            var straightened = new Dictionary<int, RoadLine>();
            var parts = new List<RoadPathPart>();
            double length = path.Length;
            double before = 0;
            foreach (RoadPathPart part in path.Parts)
            {
                if (before > 0)
                {
                    double share = before / length;
                    nodes[RoadPath.JointBefore(network, part)] = new Vec3(
                        from.X + (to.X - from.X) * share, from.Y + (to.Y - from.Y) * share,
                        from.Z + (to.Z - from.Z) * share);
                }

                before += part.Length;
                Road road = network.FindRoad(part.RoadId);
                flattened[road.Id] = new RoadLine(road.Corners, HeightsOutside(road, part));

                int last = part.EndCorner < 0 ? road.Corners.Count : part.EndCorner;
                List<RoadCorner> corners = road.Clone().Corners;
                corners.RemoveRange(part.StartCorner + 1, last - part.StartCorner - 1);
                straightened[road.Id] = new RoadLine(corners, null);
                parts.Add(new RoadPathPart(
                    part.RoadId, part.IsReversed, 0, 0, part.StartCorner,
                    part.EndCorner < 0 ? -1 : part.StartCorner + 1));
            }

            // 区間の外の高さの点は、形が変わったあとも同じ場所に残す。
            EditResult result = editor.Reshape(new Dictionary<int, Vec3>(), flattened);
            result = result.Success ? editor.Reshape(nodes, straightened) : result;
            return result.Success ? SetHeights(editor, Measure(editor, parts), null) : result;
        }

        /// <summary>区間の坂を整える。区間の両端の高さと、上から見た形は変えない。</summary>
        /// <returns>区間の端が区間の中の道路に付いていれば <see cref="EditError.AttachedEnd"/>。</returns>
        public static EditResult Slope(RoadNetworkEditor editor, RoadPath path, SlopePlan plan)
        {
            if (!Vec3.IsNumber(plan.EaseLength) || !Vec3.IsNumber(plan.Rise))
            {
                return EditResult.Failed(EditError.NotFinite);
            }

            if (path.EndsOnItself(editor.Network))
            {
                return EditResult.Failed(EditError.AttachedEnd);
            }

            switch (plan.Kind)
            {
                case SlopeKind.EaseEnds:
                    return Ease(editor, path, plan.EaseLength, 0, 0);
                case SlopeKind.MatchNeighbours:
                    return Ease(
                        editor, path, plan.EaseLength, GradeOutside(editor, path, true), GradeOutside(editor, path, false));
                case SlopeKind.Hill:
                    (Vec3 start, Vec3 end) = EndsOf(editor.Network, path);
                    return SetHeights(editor, path, new[] { (path.Length / 2, (start.Y + end.Y) / 2 + plan.Rise) });
                default:
                    return SetHeights(editor, path, null);
            }
        }

        /// <summary>両端の勾配を決めた坂にする。</summary>
        /// <param name="length">端から折れ点までの長さ。0以下なら自動。</param>
        /// <param name="first">始まりの勾配。決めないなら null。</param>
        /// <param name="last">終わりの勾配。決めないなら null。</param>
        private static EditResult Ease(
            RoadNetworkEditor editor, RoadPath path, double length, double? first, double? last)
        {
            (Vec3 start, Vec3 end) = EndsOf(editor.Network, path);
            double longest = path.Length / 4;
            double ease = Math.Min(longest, length > 0 ? length : ShortestEase());
            var bends = new List<(double Distance, double Height)>();
            if (first is double up)
            {
                bends.Add((ease, start.Y + up * ease));
            }

            if (last is double down)
            {
                bends.Add((path.Length - ease, end.Y - down * ease));
            }

            return SetHeights(editor, path, bends);

            // 丸みが、設計速度の目安より短くならない長さ。
            double ShortestEase()
            {
                DesignStandard standard = StandardOf(editor, path);
                double tooShort = standard.MinVerticalLength / 2;
                if (tooShort >= longest || IsEnough(tooShort))
                {
                    return tooShort;
                }

                double enough = tooShort;
                double step = (longest - tooShort) / 100;
                while (enough < longest && !IsEnough(enough))
                {
                    tooShort = enough;
                    enough += step;
                }

                for (int i = 0; i < 40; i++)
                {
                    double middle = (tooShort + enough) / 2;
                    (tooShort, enough) = IsEnough(middle) ? (tooShort, middle) : (middle, enough);
                }

                return enough;

                bool IsEnough(double candidate)
                {
                    double bent = candidate * ((first == null ? 0 : 1) + (last == null ? 0 : 1));
                    double grade = (end.Y - start.Y - ((first ?? 0) + (last ?? 0)) * candidate) / (path.Length - bent);
                    return (first == null || 2 * candidate >= standard.VerticalLength(grade - first.Value))
                        && (last == null || 2 * candidate >= standard.VerticalLength(last.Value - grade));
                }
            }
        }

        /// <summary>区間のすぐ外の勾配。丸みは除き、区間の進む向きに見る。</summary>
        /// <returns>区間の外に続くものがなければ null。</returns>
        private static double? GradeOutside(RoadNetworkEditor editor, RoadPath path, bool isFirst)
        {
            RoadNetwork network = editor.Network;
            RoadPathPart part = path.Parts[isFirst ? 0 : path.Parts.Count - 1];
            Road road = network.FindRoad(part.RoadId);
            RoadShape shape = ShapeOf(editor, road);
            bool isStart = isFirst != part.IsReversed;
            int sign = part.IsReversed ? -1 : 1;
            if ((isStart ? part.StartCorner : part.EndCorner) >= 0)
            {
                return shape.Heights.GradeBeside(isStart ? part.Start : part.End, !isStart) * sign;
            }

            int nodeId = isStart ? road.StartNodeId : road.EndNodeId;
            Vec2 outward = Outward(shape, isStart) * -1;
            double best = SmallestCosine;
            double? grade = null;
            var inside = new HashSet<int>(path.Parts.Select(item => item.RoadId));
            foreach (Road other in network.Roads.Where(item => item.Uses(nodeId) && !inside.Contains(item.Id)))
            {
                RoadShape beside = ShapeOf(editor, other);
                bool isOtherStart = other.StartNodeId == nodeId;
                double straightness = beside == null ? -1 : Vec2.Dot(outward, Outward(beside, isOtherStart));
                if (straightness > best)
                {
                    // 相手が点から離れていく向きを、区間の進む向きに直す。
                    double leaving = beside.Heights.GradeBeside(isOtherStart ? 0 : beside.Length, isOtherStart)
                        * (isOtherStart ? 1 : -1);
                    best = straightness;
                    grade = isFirst ? -leaving : leaving;
                }
            }

            return grade;
        }

        /// <summary>道路が、端から離れていく向き。</summary>
        private static Vec2 Outward(RoadShape shape, bool isStart) =>
            shape.Plan.PointAt(isStart ? 0 : shape.Length).Direction * (isStart ? 1 : -1);

        private static (Vec3 Start, Vec3 End) EndsOf(RoadNetwork network, RoadPath path) => (
            EndOf(network, path.Parts[0], true), EndOf(network, path.Parts[path.Parts.Count - 1], false));

        /// <summary>1本だけが使い、ほかの道路に付いていない端か。</summary>
        public static bool CanConnect(RoadNetwork network, int nodeId)
        {
            Road[] roads = network.Roads.Where(road => road.Uses(nodeId)).ToArray();
            return network.FindNode(nodeId)?.OnRoadId == 0
                && roads.Length == 1 && roads[0].StartNodeId != roads[0].EndNodeId;
        }

        /// <summary>
        /// 2つの端を、それぞれの道路から滑らかに続くカーブでつなぐ。種類が同じなら、つないだ道路と1本にまとまる。
        /// </summary>
        /// <returns><see cref="CanConnect"/> でない端なら <see cref="EditError.NotFound"/>。</returns>
        public static EditResult Connect(RoadNetworkEditor editor, int firstNodeId, int secondNodeId, string typeId)
        {
            RoadNetwork network = editor.Network;
            if (firstNodeId == secondNodeId || !CanConnect(network, firstNodeId) || !CanConnect(network, secondNodeId))
            {
                return EditResult.Failed(EditError.NotFound);
            }

            RoadType type = editor.Types.Find(typeId);
            if (type == null)
            {
                return EditResult.Failed(EditError.UnknownType);
            }

            RoadNode start = network.FindNode(firstNodeId);
            RoadNode end = network.FindNode(secondNodeId);
            double radius = DesignStandard.For(StandardRoadTypes.OrMissing(type).DesignSpeed).MinRadius;
            return EndConnection.TryFind(
                start.Position, ExtensionOf(editor, firstNodeId), end.Position, ExtensionOf(editor, secondNodeId), radius,
                out List<RoadCorner> corners)
                ? editor.AddRoad(new Road { TypeId = typeId, Corners = corners }, start, end)
                : EditResult.Failed(EditError.TooSharp);
        }

        /// <summary>区間の道路を、同じ間隔で並べてコピーする。場所ごとの変更は写さない。</summary>
        /// <param name="path">端から端までの道路だけでできたもの。角で始まるか終わるなら <see cref="EditError.NoPath"/>。</param>
        public static EditResult CopyParallel(RoadNetworkEditor editor, RoadPath path, CopyPlan plan)
        {
            if (!Vec3.IsNumber(plan.Gap) || !Vec3.IsNumber(plan.Height))
            {
                return EditResult.Failed(EditError.NotFinite);
            }

            if (Math.Abs(plan.Gap) < SamePoint && Math.Abs(plan.Height) < SamePoint)
            {
                return EditResult.Failed(EditError.NotFound);
            }

            if (!path.CoversWholeRoads)
            {
                return EditResult.Failed(EditError.NoPath);
            }

            return string.IsNullOrEmpty(plan.TypeId) || editor.Types.Find(plan.TypeId) != null
                ? new RoadCopier(editor, plan).Copy(path)
                : EditResult.Failed(EditError.UnknownType);
        }

        /// <summary>道路を端から先へ延ばす向き。</summary>
        private static Vec2 ExtensionOf(RoadNetworkEditor editor, int nodeId)
        {
            Road road = editor.Network.Roads.First(item => item.Uses(nodeId));
            return Outward(ShapeOf(editor, road), road.StartNodeId == nodeId) * -1;
        }

        /// <summary>区間の高さを、渡した折れ点を通る坂にする。両端の高さは変えない。</summary>
        /// <param name="bends">区間の始まりから測った距離と高さ。両端は入れない。まっすぐ結ぶだけなら null。</param>
        private static EditResult SetHeights(
            RoadNetworkEditor editor, RoadPath path, IReadOnlyList<(double Distance, double Height)> bends)
        {
            RoadNetwork network = editor.Network;
            (Vec3 start, Vec3 end) = EndsOf(network, path);
            var points = new List<(double Distance, double Height)> { (0, start.Y), (path.Length, end.Y) };
            points.InsertRange(1, bends ?? Array.Empty<(double, double)>());
            HeightProfile profile = ProfileSolver.Solve(points, StandardOf(editor, path));

            var nodes = new Dictionary<int, Vec3>();
            var lines = new Dictionary<int, RoadLine>();
            double before = 0;
            foreach (RoadPathPart part in path.Parts)
            {
                if (before > 0)
                {
                    int joint = RoadPath.JointBefore(network, part);
                    nodes[joint] = new Vec3(network.FindNode(joint).Position.Plan, profile.HeightAt(before));
                }

                // 坂の丸みが道路の継ぎ目をまたぐときは、道路ごとの丸みに分ける。
                List<(double Distance, double Height)> cut = profile.Cut(before, before + part.Length)
                    .Select(point => (ToRoad(point.Distance), point.Height)).OrderBy(point => point.Item1).ToList();
                lines[part.RoadId] = LineOf(editor, part, cut);
                before += part.Length;

                double ToRoad(double distance) =>
                    part.IsReversed ? part.End - (distance - before) : part.Start + distance - before;
            }

            return editor.Reshape(nodes, lines);
        }

        /// <param name="points">部分の両端を含む折れ線。道路の始点から測った距離の順。</param>
        private static RoadLine LineOf(
            RoadNetworkEditor editor, RoadPathPart part, List<(double Distance, double Height)> points)
        {
            Road road = editor.Network.FindRoad(part.RoadId);
            List<RoadCorner> corners = road.Clone().Corners;
            var line = new HeightLine(points);
            SolvedCorner[] inside = ShapeOf(editor, road).Plan.Corners.Where(solved => IsInside(part, solved.Index))
                .ToArray();
            foreach (SolvedCorner solved in inside)
            {
                corners[solved.Index].Position =
                    new Vec3(corners[solved.Index].Position.Plan, line.At(solved.MiddleDistance));
            }

            IEnumerable<RoadHeight> added = points.Skip(1).Take(points.Count - 2)
                .Where(point => inside.All(solved => Math.Abs(solved.MiddleDistance - point.Distance) > SamePoint))
                .Select(point => new RoadHeight { Distance = point.Distance, Height = point.Height });
            return new RoadLine(corners, HeightsOutside(road, part).Concat(added).ToList());
        }

        private static List<RoadHeight> HeightsOutside(Road road, RoadPathPart part) => road.Heights
            .Where(height => (part.StartCorner >= 0 && height.Distance < part.Start - AtEdge)
                || (part.EndCorner >= 0 && height.Distance > part.End + AtEdge))
            .ToList();

        private static bool IsInside(RoadPathPart part, int corner) =>
            corner > part.StartCorner && (part.EndCorner < 0 || corner < part.EndCorner);

        /// <summary>形が変わったあとの長さを測り直す。</summary>
        private static RoadPath Measure(RoadNetworkEditor editor, IEnumerable<RoadPathPart> parts) =>
            new RoadPath(parts.Select(part =>
            {
                RoadShape shape = ShapeOf(editor, editor.Network.FindRoad(part.RoadId));
                double start = part.StartCorner < 0 ? 0 : MiddleOf(part.StartCorner);
                double end = part.EndCorner < 0 ? shape.Length : MiddleOf(part.EndCorner);
                return new RoadPathPart(
                    part.RoadId, part.IsReversed, start, end, part.StartCorner, part.EndCorner);

                double MiddleOf(int corner) =>
                    shape.Plan.Corners.First(solved => solved.Index == corner).MiddleDistance;
            }).ToList());

        /// <summary>部分の、進む向きに見た始まりか終わりの点。</summary>
        private static Vec3 EndOf(RoadNetwork network, RoadPathPart part, bool isFirst)
        {
            Road road = network.FindRoad(part.RoadId);
            bool isStart = isFirst != part.IsReversed;
            int corner = isStart ? part.StartCorner : part.EndCorner;
            return corner >= 0
                ? road.Corners[corner].Position
                : network.FindNode(isStart ? road.StartNodeId : road.EndNodeId).Position;
        }

        /// <summary>区間の道路の中で、いちばん速い道路の目安。</summary>
        private static DesignStandard StandardOf(RoadNetworkEditor editor, RoadPath path) =>
            DesignStandard.For(path.Parts.Max(part => StandardRoadTypes.OrMissing(
                editor.Types.Find(editor.Network.FindRoad(part.RoadId).TypeId)).DesignSpeed));

        private static RoadShape ShapeOf(RoadNetworkEditor editor, Road road) =>
            RoadShapeBuilder.Build(editor.Network, road, editor.Types);
    }
}
