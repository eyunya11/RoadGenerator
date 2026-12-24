using System;
using System.Collections.Generic;
using System.Linq;

namespace RoadGenerator.Core
{
    /// <summary>引く途中の道路から、できあがりを作る。</summary>
    public static class RoadDrawing
    {
        private const double SamePoint = 0.01;

        /// <summary>道路のいちばん低い面と、地面との間（m）。重なってちらつくのを防ぐ。</summary>
        private const double GroundGap = 0.05;

        /// <summary>平らな地面に埋まらないように、道路の中央を地面から上げる高さ。車道は外へ向かって下がるため。</summary>
        /// <param name="type">種類がなければ null。</param>
        public static double GroundLift(RoadType type)
        {
            if (type == null || !type.IsValid)
            {
                return GroundGap;
            }

            double lowest = SectionLayout.Build(type.SectionFor(RoadForm.Auto), true).Strips
                .Min(strip => Math.Min(strip.LeftHeight, strip.RightHeight));
            return GroundGap + Math.Max(0, -lowest);
        }

        /// <summary>次の点を <paramref name="aim"/> に置いて終えたときの、できあがりを調べる。元の道路網は変えない。</summary>
        public static DrawingPreview Preview(RoadNetwork network, IRoadTypeSource types, RoadDraft draft, Vec3 aim)
        {
            var preview = new DrawingPreview { Network = network.Clone() };
            Measure(preview, draft, aim);

            var editor = new RoadNetworkEditor(preview.Network, types);
            preview.Error = Add(editor, draft, draft.Points.Append(aim).ToList()).Error;
            preview.ChangedRoadIds = editor.ChangedRoadIds;

            var warnings = new List<PlacedWarning>();
            foreach (int id in editor.ChangedRoadIds)
            {
                Road road = preview.Network.FindRoad(id);
                RoadShape shape = road == null ? null : RoadShapeBuilder.Build(preview.Network, road, types);
                if (shape == null)
                {
                    continue;
                }

                warnings.AddRange(RoadChecker.Check(shape, types.Find(road.TypeId))
                    .Select(warning => new PlacedWarning(shape.PointAt(warning.Distance).Position, warning)));
                if (draft.Points.Count > 0)
                {
                    Vec2 last = draft.Points[draft.Points.Count - 1].Plan;
                    SolvedCorner corner = shape.Plan.Corners.LastOrDefault(
                        solved => (solved.Position - last).Length <= SamePoint);
                    preview.Radius = corner?.Radius ?? preview.Radius;
                }
            }

            preview.Warnings = warnings;
            return preview;
        }

        /// <summary>置いた点で道路を作る。2本同時なら、2本とも作る。</summary>
        public static EditResult Commit(RoadNetworkEditor editor, RoadDraft draft) => Add(editor, draft, draft.Points);

        /// <returns>1本目の結果。2本目が作れなくても、1本目は作る。</returns>
        private static EditResult Add(RoadNetworkEditor editor, RoadDraft draft, IReadOnlyList<Vec3> points)
        {
            // ほかの道路とまとまると角が変わるので、2本目の形は、まとまる前の線から求めておく。
            bool hasSecond = TryBuildSecond(
                editor.Types, draft, points, out Vec3 start, out List<RoadCorner> corners, out Vec3 end);
            EditResult result = editor.AddRoad(draft.TypeId, points);
            if (result.Success && hasSecond)
            {
                editor.AddRoad(draft.TypeId, start, corners, end);
            }

            return result;
        }

        private static bool TryBuildSecond(
            IRoadTypeSource types, RoadDraft draft, IReadOnlyList<Vec3> points,
            out Vec3 start, out List<RoadCorner> corners, out Vec3 end)
        {
            start = end = default;
            corners = null;
            if (!draft.IsParallel)
            {
                return false;
            }

            var alone = new RoadNetwork();
            EditResult result = new RoadNetworkEditor(alone, types).AddRoad(draft.TypeId, points);
            if (!result.Success)
            {
                return false;
            }

            Road road = alone.FindRoad(result.RoadId);
            return ParallelLine.TryBuild(
                alone.FindNode(road.StartNodeId).Position, road.Corners, alone.FindNode(road.EndNodeId).Position,
                RoadShapeBuilder.Build(alone, road, types).Plan, draft.ParallelGap, out start, out corners, out end);
        }

        private static void Measure(DrawingPreview preview, RoadDraft draft, Vec3 aim)
        {
            int count = draft.Points.Count;
            if (count == 0)
            {
                return;
            }

            Vec3 last = draft.Points[count - 1];
            Vec2 line = aim.Plan - last.Plan;
            preview.Length = line.Length;
            if (line.Length <= SamePoint)
            {
                return;
            }

            preview.Grade = (aim.Y - last.Y) / line.Length;
            Vec2? before = count > 1 ? last.Plan - draft.Points[count - 2].Plan : draft.StartDirection;
            if (before != null)
            {
                preview.Angle = Math.Atan2(Vec2.Cross(before.Value, line), Vec2.Dot(before.Value, line));
            }
        }
    }
}
