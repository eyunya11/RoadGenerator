using System;
using System.Collections.Generic;
using System.Linq;
using RoadGenerator.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace RoadGenerator.UnityRuntime
{
    /// <summary>Coreが作ったメッシュを、Unityのメッシュに移す。</summary>
    public static class RoadMeshConverter
    {
        /// <param name="isForDisplay">
        /// 表示用なら、<see cref="RoadMeshChunk.Parts"/> の順にサブメッシュを分け、接線も付ける。
        /// 当たり判定用なら、1つにまとめる。
        /// </param>
        /// <returns>使い終わったら、呼んだ側が消す。</returns>
        public static Mesh ToMesh(RoadMeshChunk chunk, bool isForDisplay)
        {
            IReadOnlyList<RoadMeshPart> parts = chunk.Parts;
            int count = parts.Sum(part => part.Positions.Length / 3);
            var vertices = new Vector3[count];
            var normals = new Vector3[count];
            var uvs = new Vector2[count];
            var indices = new List<int[]>();
            int first = 0;
            foreach (RoadMeshPart part in parts)
            {
                int size = part.Positions.Length / 3;
                for (int i = 0; i < size; i++)
                {
                    vertices[first + i] = Read3(part.Positions, i);
                    normals[first + i] = Read3(part.Normals, i);
                    uvs[first + i] = new Vector2(part.Uvs[2 * i], part.Uvs[2 * i + 1]);
                }

                int offset = first;
                indices.Add(Array.ConvertAll(part.Indices, index => index + offset));
                first += size;
            }

            if (!isForDisplay)
            {
                indices = new List<int[]> { indices.SelectMany(part => part).ToArray() };
            }

            // SetVertexBufferData を使うと、大きさの値がおかしくなって道路が消えることがあった。
            var mesh = new Mesh { name = "Road", indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.subMeshCount = indices.Count;
            for (int i = 0; i < indices.Count; i++)
            {
                mesh.SetTriangles(indices[i], i, false);
            }

            mesh.RecalculateBounds();
            if (isForDisplay)
            {
                // 差し替えた材質で、凹凸の画像を使えるようにする。
                mesh.RecalculateTangents();
            }

            return mesh;
        }

        private static Vector3 Read3(float[] values, int index) =>
            new Vector3(values[3 * index], values[3 * index + 1], values[3 * index + 2]);
    }
}
