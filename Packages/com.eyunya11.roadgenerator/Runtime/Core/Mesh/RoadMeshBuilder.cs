using System;
using System.Collections.Generic;
using System.Linq;

namespace RoadGenerator.Core
{
    /// <summary>道路の形と断面から、メッシュを作る。</summary>
    public static class RoadMeshBuilder
    {
        private const double ShortestChunk = 1;

        /// <param name="type">null か、設定がおかしければ、代わりの種類で作る。</param>
        /// <param name="ranges">場所ごとの変更。後ろのものほど優先する。</param>
        public static RoadMesh Build(
            RoadShape shape, RoadType type, IReadOnlyList<RoadRange> ranges, MeshQuality quality) =>
            Build(shape, type, ranges, quality, RoadExtras.None);

        /// <param name="type">null か、設定がおかしければ、代わりの種類で作る。</param>
        /// <param name="ranges">場所ごとの変更。後ろのものほど優先する。</param>
        /// <param name="extras">面を張らない区間、横断歩道、断面の線のほかに引く線。面を張らない区間の切り口は、ふさがない。</param>
        public static RoadMesh Build(
            RoadShape shape, RoadType type, IReadOnlyList<RoadRange> ranges, MeshQuality quality,
            RoadExtras extras)
        {
            IReadOnlyList<RoadGap> gaps = extras.Gaps;
            Vec3 origin = shape.PointAt(0).Position;
            if (shape.Length <= RoadSampler.SameDistance)
            {
                return new RoadMesh(origin, Array.Empty<RoadMeshChunk>());
            }

            var sections = new SectionPlan(StandardRoadTypes.OrMissing(type), ranges, quality, shape.Length, extras);
            double left = sections.LeftWidth;
            double right = sections.RightWidth;

            double chunkLength = quality.ChunkLength >= ShortestChunk ? quality.ChunkLength : ShortestChunk;
            var required = new List<double>(sections.Breaks);
            required.AddRange(gaps.SelectMany(gap => new[] { gap.Start, gap.End }));
            AddMultiples(required, chunkLength, shape.Length);
            if (sections.HasDashes)
            {
                AddMultiples(required, RoadMeshChunkBuilder.DashLength, shape.Length);
            }

            required.AddRange(RoadFrames.TaperDistances(shape.Plan, left, right));
            double[] distances = RoadSampler.Sample(shape, quality.CurveError, left, right, required);
            RoadFrame[] frames = RoadFrames.Create(shape, distances, left, right);

            var chunks = new List<(double Start, double End, RoadMeshChunkBuilder Builder)>();
            RoadMeshChunkBuilder chunk = null;
            int chunkStart = 0;
            int chunkEnd = 0;
            StripProfile last = null;
            bool isAfterGap = false;
            for (int i = 0; i + 1 < frames.Length; i++)
            {
                double middle = (distances[i] + distances[i + 1]) / 2;
                if (gaps.Any(gap => gap.Start < middle && middle < gap.End))
                {
                    last = null;
                    isAfterGap = true;
                    continue;
                }

                if (chunk != null && ChunkOf(i) != ChunkOf(chunkStart))
                {
                    chunks.Add((distances[chunkStart], distances[chunkEnd], chunk));
                    chunk = null;
                }

                if (chunk == null)
                {
                    chunk = new RoadMeshChunkBuilder();
                    chunkStart = i;
                }

                SectionPiece piece = sections.PieceAt(middle);
                StripProfile start = sections.ProfileAt(piece, distances[i]);
                StripProfile end = sections.ProfileAt(piece, distances[i + 1]);
                if (last == null || !last.Matches(start))
                {
                    // 断面が変わる所は、手前と先の両方の切り口をふさぐ。
                    if (last != null)
                    {
                        chunk.AddCap(frames[i], last, true);
                    }

                    if (!isAfterGap)
                    {
                        chunk.AddCap(frames[i], start, false);
                    }

                    chunk.Break();
                }

                chunk.AddSpan(frames[i], start, frames[i + 1], end);
                last = end;
                chunkEnd = i + 1;
                isAfterGap = false;
            }

            if (chunk != null)
            {
                if (last != null)
                {
                    chunk.AddCap(frames[frames.Length - 1], last, true);
                }

                chunks.Add((distances[chunkStart], distances[chunkEnd], chunk));
            }

            IEnumerable<RoadMark> marks = quality.RoadText ? extras.Marks.Concat(extras.Texts) : extras.Marks;
            RoadMeshChunkBuilder.AddMarks(
                chunks.Select(item => item.Builder).ToArray(),
                marks.Where(_ => quality.Lines).Select(mark => mark.MoveBy(origin.Plan * -1)).ToArray());
            return new RoadMesh(origin, chunks.Select(
                item => new RoadMeshChunk(item.Start, item.End, item.Builder.Build())).ToArray());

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
