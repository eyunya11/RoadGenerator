using System;
using System.Collections.Generic;

namespace RoadGenerator.Core
{
    /// <summary>道路の形と断面から、メッシュを作る。</summary>
    public static class RoadMeshBuilder
    {
        private const double ShortestChunk = 1;

        /// <param name="type">null か、設定がおかしければ、代わりの種類で作る。</param>
        /// <param name="ranges">場所ごとの変更。後ろのものほど優先する。</param>
        public static RoadMesh Build(
            RoadShape shape, RoadType type, IReadOnlyList<RoadRange> ranges, MeshQuality quality)
        {
            Vec3 origin = shape.PointAt(0).Position;
            if (shape.Length <= RoadSampler.SameDistance)
            {
                return new RoadMesh(origin, Array.Empty<RoadMeshChunk>());
            }

            var sections = new SectionPlan(StandardRoadTypes.OrMissing(type), ranges, quality, shape.Length);
            double left = sections.LeftWidth;
            double right = sections.RightWidth;

            double chunkLength = quality.ChunkLength >= ShortestChunk ? quality.ChunkLength : ShortestChunk;
            var required = new List<double>(sections.Breaks);
            AddMultiples(required, chunkLength, shape.Length);
            if (sections.HasDashes)
            {
                AddMultiples(required, RoadMeshChunkBuilder.DashLength, shape.Length);
            }

            required.AddRange(RoadFrames.TaperDistances(shape.Plan, left, right));
            double[] distances = RoadSampler.Sample(shape, quality.CurveError, left, right, required);
            RoadFrame[] frames = RoadFrames.Create(shape, distances, left, right);

            var chunks = new List<RoadMeshChunk>();
            var chunk = new RoadMeshChunkBuilder();
            int chunkStart = 0;
            SectionProfile last = null;
            for (int i = 0; i + 1 < frames.Length; i++)
            {
                if (ChunkOf(i) != ChunkOf(chunkStart))
                {
                    chunks.Add(new RoadMeshChunk(distances[chunkStart], distances[i], chunk.Build()));
                    chunk = new RoadMeshChunkBuilder();
                    chunkStart = i;
                }

                SectionPiece piece = sections.PieceAt((distances[i] + distances[i + 1]) / 2);
                SectionProfile start = piece.At(distances[i]);
                SectionProfile end = piece.At(distances[i + 1]);
                if (last == null || !last.Matches(start))
                {
                    // 断面が変わる所は、手前と先の両方の切り口をふさぐ。
                    if (last != null)
                    {
                        chunk.AddCap(frames[i], last, true);
                    }

                    chunk.AddCap(frames[i], start, false);
                    chunk.Break();
                }

                chunk.AddSpan(frames[i], start, frames[i + 1], end);
                last = end;
            }

            chunk.AddCap(frames[frames.Length - 1], last, true);
            chunks.Add(new RoadMeshChunk(distances[chunkStart], shape.Length, chunk.Build()));
            return new RoadMesh(origin, chunks);

            double ChunkOf(int index) => Math.Floor((distances[index] + distances[index + 1]) / 2 / chunkLength);
        }

        private static void AddMultiples(List<double> distances, double step, double length)
        {
            for (int i = 1; i * step < length; i++)
            {
                distances.Add(i * step);
            }
        }
    }
}
