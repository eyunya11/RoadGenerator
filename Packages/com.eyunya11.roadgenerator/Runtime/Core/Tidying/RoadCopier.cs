using System;
using System.Collections.Generic;
using System.Linq;

namespace RoadGenerator.Core
{
    /// <summary>区間の道路を、横と上下にずらしてコピーする。</summary>
    internal sealed class RoadCopier
    {
        private const double SamePoint = 0.01;

        /// <summary>継ぎ目がこれより真後ろに近く折り返していれば、ずらした線がつながらない。cos(170度)。</summary>
        private const double SharpestJoint = -0.985;

        private readonly RoadNetworkEditor _editor;
        private readonly CopyPlan _plan;

        public RoadCopier(RoadNetworkEditor editor, CopyPlan plan)
        {
            _editor = editor;
            _plan = plan;
        }

        public EditResult Copy(RoadPath path)
        {
            RoadNetwork network = _editor.Network;
            var copies = new List<(Road Road, Vec3 Start, Vec3 End)>();
            foreach (RoadPathPart part in path.Parts)
            {
                if (!TryShift(part, out Road road, out Vec3 start, out Vec3 end))
                {
                    return EditResult.Failed(EditError.TooSharp);
                }

                copies.Add((road, start, end));
            }

            RoadPathPart first = path.Parts[0];
            RoadPathPart last = path.Parts[path.Parts.Count - 1];
            bool isClosed = JointAfter(last) == RoadPath.JointBefore(network, first);
            for (int i = isClosed ? 0 : 1; i < copies.Count; i++)
            {
                int previous = i > 0 ? i - 1 : copies.Count - 1;
                if (!TryMeet(path.Parts[previous], path.Parts[i], out Vec3 joint))
                {
                    return EditResult.Failed(EditError.TooSharp);
                }

                copies[previous] = WithEnd(copies[previous], !path.Parts[previous].IsReversed, joint);
                copies[i] = WithEnd(copies[i], path.Parts[i].IsReversed, joint);
            }

            EditResult result = null;
            for (int i = 0; i < copies.Count; i++)
            {
                (Road road, Vec3 start, Vec3 end) = copies[i];
                road.Heights = CopyHeights(path.Parts[i], road, start, end);
                result = _plan.IsReversed
                    ? _editor.AddRoad(Reversed(road, start, end), end, start, true)
                    : _editor.AddRoad(road, start, end, true);
                if (!result.Success)
                {
                    return result;
                }
            }

            return EditResult.Done(result.RoadId, _editor.ChangedRoadIds);
        }

        /// <summary>道路1本をずらす。向きは元のまま。</summary>
        private bool TryShift(RoadPathPart part, out Road copy, out Vec3 start, out Vec3 end)
        {
            Road road = _editor.Network.FindRoad(part.RoadId);
            start = _editor.Network.FindNode(road.StartNodeId).Position;
            end = _editor.Network.FindNode(road.EndNodeId).Position;
            List<RoadCorner> corners = road.Clone().Corners;
            double gap = part.IsReversed ? -_plan.Gap : _plan.Gap;
            bool isShifted = Math.Abs(gap) < SamePoint || ParallelLine.TryBuild(
                start, road.Corners, end, ShapeOf(road).Plan, gap, out start, out corners, out end);

            var up = new Vec3(0, _plan.Height, 0);
            start += up;
            end += up;
            corners.ForEach(corner => corner.Position += up);
            copy = new Road
            {
                TypeId = string.IsNullOrEmpty(_plan.TypeId) ? road.TypeId : _plan.TypeId,
                HasCollider = road.HasCollider,
                Corners = corners,
            };
            return isShifted;
        }

        /// <summary>隣り合う道路をずらした線が交わる所。</summary>
        private bool TryMeet(RoadPathPart before, RoadPathPart after, out Vec3 joint)
        {
            Vec2 right1 = RightAt(before, before.IsReversed);
            Vec2 right2 = RightAt(after, !after.IsReversed);
            double cosine = Vec2.Dot(right1, right2);
            Vec3 place = _editor.Network.FindNode(RoadPath.JointBefore(_editor.Network, after)).Position;
            joint = new Vec3(
                place.Plan + (right1 + right2) * (_plan.Gap / (1 + cosine)), place.Y + _plan.Height);
            return cosine > SharpestJoint;
        }

        /// <summary>区間の進む向きの右。</summary>
        /// <param name="isAtStart">道路の始点で見るか。</param>
        private Vec2 RightAt(RoadPathPart part, bool isAtStart)
        {
            RoadShape shape = ShapeOf(_editor.Network.FindRoad(part.RoadId));
            Vec2 left = shape.Plan.PointAt(isAtStart ? 0 : shape.Length).Direction.Left();
            return part.IsReversed ? left : left * -1;
        }

        private int JointAfter(RoadPathPart part)
        {
            Road road = _editor.Network.FindRoad(part.RoadId);
            return part.IsReversed ? road.StartNodeId : road.EndNodeId;
        }

        private static (Road, Vec3, Vec3) WithEnd((Road Road, Vec3 Start, Vec3 End) copy, bool isEnd, Vec3 position) =>
            isEnd ? (copy.Road, copy.Start, position) : (copy.Road, position, copy.End);

        /// <summary>高さの点を、元の道路と並ぶ場所に置く。</summary>
        private List<RoadHeight> CopyHeights(RoadPathPart part, Road copy, Vec3 start, Vec3 end)
        {
            Road road = _editor.Network.FindRoad(part.RoadId);
            if (road.Heights.Count == 0)
            {
                return new List<RoadHeight>();
            }

            var alone = new RoadNetwork();
            alone.Nodes.Add(new RoadNode { Id = 1, Position = start });
            alone.Nodes.Add(new RoadNode { Id = 2, Position = end });
            Road placed = copy.Clone();
            (placed.StartNodeId, placed.EndNodeId) = (1, 2);
            RoadShape source = ShapeOf(road);
            RoadShape target = RoadShapeBuilder.Build(alone, placed, _editor.Types);

            // カーブの始まりと終わりを対応させ、間は比例で求める。
            double[] from = PlacesOf(source);
            double[] to = PlacesOf(target);
            if (from.Length != to.Length)
            {
                from = new[] { 0, source.Length };
                to = new[] { 0, target.Length };
            }

            var places = new HeightLine(from.Zip(to, (a, b) => (a, b)));
            return road.Heights
                .Where(height => height.Distance > 0 && height.Distance < source.Length)
                .Select(height => new RoadHeight
                {
                    Distance = places.At(height.Distance), Height = height.Height + _plan.Height,
                }).ToList();
        }

        private static double[] PlacesOf(RoadShape shape) => shape.Plan.Corners
            .SelectMany(corner => new[] { corner.StartDistance, corner.EndDistance })
            .Prepend(0).Append(shape.Length).ToArray();

        private Road Reversed(Road road, Vec3 start, Vec3 end)
        {
            Road reversed = road.Clone();
            reversed.Corners = Enumerable.Reverse(road.Corners).Select(corner => corner.Reversed()).ToList();
            if (road.Heights.Count > 0)
            {
                RoadType type = StandardRoadTypes.OrMissing(_editor.Types.Find(road.TypeId));
                SectionLayout layout = SectionLayout.Build(type.SectionFor(RoadForm.Auto), false);
                double length = PlanSolver.Solve(
                    start.Plan, road.Corners, end.Plan, layout.LeftWidth, layout.RightWidth).Length;
                reversed.Heights.ForEach(height => height.Distance = length - height.Distance);
            }

            return reversed;
        }

        private RoadShape ShapeOf(Road road) => RoadShapeBuilder.Build(_editor.Network, road, _editor.Types);
    }
}
