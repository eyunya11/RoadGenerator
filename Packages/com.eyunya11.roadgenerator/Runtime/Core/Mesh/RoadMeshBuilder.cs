using System;
using System.Collections.Generic;
using System.Linq;

namespace RoadGenerator.Core
{
    /// <summary>道路の形と断面から、メッシュを作る。</summary>
    public static class RoadMeshBuilder
    {
        private const double ShortestChunk = 1;

        public static RoadMesh Build(RoadShape shape, RoadType type, MeshQuality quality)
        {
            Vec3 origin = shape.PointAt(0).Position;
            if (shape.Length <= RoadSampler.SameDistance)
            {
                return new RoadMesh(origin, Array.Empty<RoadMeshChunk>());
            }

            RoadType usable = type.IsValid ? type : StandardRoadTypes.Missing;
            var profile = new SectionProfile(SectionLayout.Build(usable.SectionFor(RoadForm.Auto), CreateOptions(quality)));
            double left = profile.Layout.LeftWidth;
            double right = profile.Layout.RightWidth;

            double chunkLength = quality.ChunkLength >= ShortestChunk ? quality.ChunkLength : ShortestChunk;
            var required = new List<double>();
            AddMultiples(required, chunkLength, shape.Length);
            if (profile.Strips.Any(strip => strip.IsDashed))
            {
                AddMultiples(required, RoadMeshChunkBuilder.DashLength, shape.Length);
            }

            required.AddRange(RoadFrames.TaperDistances(shape.Plan, left, right));
            double[] distances = RoadSampler.Sample(shape, quality.CurveError, left, right, required);
            RoadFrame[] frames = RoadFrames.Create(shape, distances);

            var chunks = new List<RoadMeshChunk>();
            var chunk = new RoadMeshChunkBuilder();
            int chunkStart = 0;
            chunk.AddCap(frames[0], profile, false);
            for (int i = 0; i + 1 < frames.Length; i++)
            {
                if (ChunkOf(i) != ChunkOf(chunkStart))
                {
                    chunks.Add(new RoadMeshChunk(distances[chunkStart], distances[i], chunk.Build()));
                    chunk = new RoadMeshChunkBuilder();
                    chunkStart = i;
                }

                chunk.AddSpan(frames[i], profile, frames[i + 1], profile);
            }

            chunk.AddCap(frames[frames.Length - 1], profile, true);
            chunks.Add(new RoadMeshChunk(distances[chunkStart], shape.Length, chunk.Build()));
            return new RoadMesh(origin, chunks);

            double ChunkOf(int index) => Math.Floor((distances[index] + distances[index + 1]) / 2 / chunkLength);
        }

        private static SectionOptions CreateOptions(MeshQuality quality) => new SectionOptions
        {
            Crown = quality.Crown,
            KerbShape = quality.KerbShape,
            Lines = quality.Lines,
            DashedLines = quality.DashedLines,
        };

        private static void AddMultiples(List<double> distances, double step, double length)
        {
            for (int i = 1; i * step < length; i++)
            {
                distances.Add(i * step);
            }
        }
    }
}
