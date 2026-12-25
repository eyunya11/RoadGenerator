using System;
using System.Collections.Generic;
using System.Linq;

namespace RoadGenerator.Core
{
    /// <summary>交差点のメッシュを作る。口では、同じ画質の道路のメッシュと頂点が重なる。</summary>
    public static class JunctionMeshBuilder
    {
        private const double Tolerance = 1e-3;

        /// <param name="index">交差点を求めたときと同じもの。</param>
        /// <returns>区切りは1つ。</returns>
        public static RoadMesh Build(RoadIndex index, Junction junction, MeshQuality quality)
        {
            JunctionOutline outline = junction.Outline;
            Vec3 origin = junction.Position;
            JunctionEdgePiece[] pieces = outline.Sides.SelectMany(side => side.Pieces).ToArray();
            JunctionStretch[] stretches = pieces.Select(piece => piece.Road).Distinct()
                .SelectMany(road => junction.Gaps.Where(item => item.RoadId == road.Id)
                    .Select(item => new JunctionStretch(road, item.Gap, RequiredOn(road), quality, origin)))
                .ToArray();

            JunctionEdge[] edges = outline.Sides
                .Select(side => new JunctionEdge(side, piece => Find(piece.Road, (piece.Start + piece.End) / 2), quality))
                .ToArray();
            Vec3[] places = outline.Places.Select(place => place.Position - origin).ToArray();
            var surface = new JunctionSurface(
                outline, edges, mouth => Find(mouth.Road, outline.MouthDistance(mouth)), places, junction.CutsMedian);

            var chunk = new RoadMeshChunkBuilder(true);
            surface.AddTo(chunk);
            foreach (JunctionEdge edge in edges)
            {
                edge.AddTo(chunk);
            }

            return new RoadMesh(origin, new[] { new RoadMeshChunk(0, 0, chunk.Build()) });

            JunctionStretch Find(JunctionRoad road, double distance) =>
                stretches.Where(stretch => stretch.Road == road)
                    .OrderBy(stretch => Math.Max(stretch.Gap.Start - distance, distance - stretch.Gap.End) > Tolerance)
                    .First();

            IEnumerable<double> RequiredOn(JunctionRoad road)
            {
                foreach (JunctionEdgePiece piece in pieces.Where(piece => piece.Road == road))
                {
                    yield return piece.Start;
                    yield return piece.End;
                }

                if (outline.Main is (JunctionArm first, JunctionArm second) 
                    && (first.Road != second.Road || (first.Pass.IsEnd && second.Pass.IsEnd)))
                {
                    foreach (JunctionArm arm in new[] { first, second }.Where(arm => arm.Road == road))
                    {
                        yield return arm.Distance
                            + arm.Sign * JunctionOutline.JoinLength(first.Road, second.Road);
                    }
                }
            }
        }
    }
}
