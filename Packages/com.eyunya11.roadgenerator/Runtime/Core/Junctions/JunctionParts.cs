using System;
using System.Collections.Generic;
using System.Linq;

namespace RoadGenerator.Core
{
    /// <summary>交差点のメッシュと線を作るための、道路の区間、縁、車道の面。位置は、交差点の位置から測る。</summary>
    internal sealed class JunctionParts
    {
        private const double Tolerance = 1e-3;

        private readonly JunctionEdgePiece[] _pieces;
        private readonly JunctionStretch[] _stretches;

        private JunctionSurface _surface;

        public JunctionParts(Junction junction, MeshQuality quality)
        {
            Outline = junction.Outline;
            Origin = junction.Position;
            Quality = quality;
            _pieces = Outline.Sides.SelectMany(side => side.Pieces).ToArray();
            _stretches = _pieces.Select(piece => piece.Road).Distinct()
                .SelectMany(road => junction.Gaps.Where(item => item.RoadId == road.Id)
                    .Select(item => new JunctionStretch(road, item.Gap, RequiredOn(road, item.Gap), quality, Origin)))
                .ToArray();
            Edges = Outline.Sides.Select(side => new JunctionEdge(
                side, piece => Find(piece.Road, (piece.Start + piece.End) / 2),
                new[] { side.Start, side.End }.Distinct().Select(CrosswalkOn).Where(crosswalk => crosswalk != null).ToArray(),
                quality)).ToArray();
        }

        public JunctionOutline Outline { get; }

        public Vec3 Origin { get; }

        public MeshQuality Quality { get; }

        /// <summary>口の順の縁。</summary>
        public IReadOnlyList<JunctionEdge> Edges { get; }

        /// <summary>縁だけを使うときに手間を掛けないよう、使うときに求める。</summary>
        public JunctionSurface Surface => _surface ??= new JunctionSurface(
            this, Outline.Places.Select(place => place.Position - Origin).ToArray());

        /// <summary>口のある区間。</summary>
        public JunctionStretch StretchOf(JunctionArm mouth) => Find(mouth.Road, Outline.MouthDistance(mouth));

        /// <summary>中央分離帯を切る、横断歩道の範囲。</summary>
        public IReadOnlyList<(double Start, double End)> MedianCutsOn(JunctionStretch stretch) =>
            Outline.Mouths.Where(mouth => mouth.Road == stretch.Road && StretchOf(mouth) == stretch)
                .Select(FindMedianCut).Where(cut => cut != null).Select(cut => cut.Value).ToArray();

        private JunctionStretch Find(JunctionRoad road, double distance) =>
            _stretches.Where(stretch => stretch.Road == road)
                .OrderBy(stretch => Math.Max(stretch.Gap.Start - distance, distance - stretch.Gap.End) > Tolerance)
                .First();

        private MouthCrosswalk CrosswalkOn(JunctionArm mouth)
        {
            MouthLayout layout = Outline.Equipment.LayoutOf(mouth);
            return layout.Equipment.HasCrosswalk
                ? new MouthCrosswalk(StretchOf(mouth), mouth, layout, Outline.MouthDistance(mouth)) : null;
        }

        private (double Start, double End)? FindMedianCut(JunctionArm mouth)
        {
            MouthLayout layout = Outline.Equipment.LayoutOf(mouth);
            (double Left, double Right)? median = mouth.Road.LayoutAt(layout.CrosswalkStartAt(0)).Median;
            return layout.Equipment.HasCrosswalk && median != null
                ? layout.CrosswalkBetween(median.Value.Left, median.Value.Right) : ((double, double)?)null;
        }

        /// <summary>必ず断面を置く距離。</summary>
        private IEnumerable<double> RequiredOn(JunctionRoad road, RoadGap gap)
        {
            var distances = new List<double>();
            foreach (JunctionEdgePiece piece in _pieces.Where(piece => piece.Road == road))
            {
                distances.Add(piece.Start);
                distances.Add(piece.End);
            }

            if (Outline.Main is (JunctionArm first, JunctionArm second)
                && (first.Road != second.Road || (first.Pass.IsEnd && second.Pass.IsEnd)))
            {
                distances.AddRange(new[] { first, second }.Where(arm => arm.Road == road).Select(
                    arm => arm.Distance + arm.Sign * JunctionOutline.JoinLength(first.Road, second.Road)));
            }

            foreach (JunctionArm mouth in Outline.Mouths.Where(mouth => mouth.Road == road))
            {
                MouthLayout layout = Outline.Equipment.LayoutOf(mouth);
                if (layout.Equipment.HasCrosswalk)
                {
                    distances.AddRange(MouthCrosswalk.BreaksAt(layout, road.Half));
                    distances.AddRange(MouthCrosswalk.BreaksAt(layout, -road.Half));
                    if (FindMedianCut(mouth) is (double start, double end))
                    {
                        distances.Add(start);
                        distances.Add(end);
                    }
                }
            }

            return distances.Where(distance => distance >= gap.Start && distance <= gap.End);
        }
    }
}
