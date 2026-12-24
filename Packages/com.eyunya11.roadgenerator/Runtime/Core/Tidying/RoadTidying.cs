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

        /// <summary>区間をまっすぐにする。途中の角を消し、途中の端は、両端を結ぶ直線の上へ移す。高さも直線にする。</summary>
        public static EditResult Straighten(RoadNetworkEditor editor, RoadPath path)
        {
            RoadNetwork network = editor.Network;
            Vec3 from = EndOf(network, path.Parts[0], true);
            Vec3 to = EndOf(network, path.Parts[path.Parts.Count - 1], false);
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

        /// <summary>区間の高さを、渡した折れ点を通る坂にする。両端の高さは変えない。</summary>
        /// <param name="bends">区間の始まりから測った距離と高さ。両端は入れない。まっすぐ結ぶだけなら null。</param>
        private static EditResult SetHeights(
            RoadNetworkEditor editor, RoadPath path, IReadOnlyList<(double Distance, double Height)> bends)
        {
            RoadNetwork network = editor.Network;
            var points = new List<(double Distance, double Height)>
            {
                (0, EndOf(network, path.Parts[0], true).Y),
                (path.Length, EndOf(network, path.Parts[path.Parts.Count - 1], false).Y),
            };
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
