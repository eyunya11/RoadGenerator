using System;
using System.Collections.Generic;
using System.Linq;
using RoadGenerator.Core;
using UnityEngine;
using Object = UnityEngine.Object;

namespace RoadGenerator.UnityRuntime
{
    /// <summary>道路1本分の表示。シーンには保存しない。</summary>
    internal sealed class RoadView : MonoBehaviour
    {
        private const HideFlags Generated = HideFlags.DontSaveInEditor | HideFlags.DontSaveInBuild
            | HideFlags.HideInHierarchy | HideFlags.NotEditable;

        private const int LevelCount = 3;

        // 粗い形に切り替える距離（m、視野角60度のとき）。形のずれが、画面の1画素くらいに収まる。
        private const float FirstSwitch = 150;
        private const float SecondSwitch = 500;
        private const float HalfViewTangent = 0.57735f;

        // 複製した道路網の表示は、元のメッシュを指す。消してよいのは自分で作ったものだけなので、写さない。
        [NonSerialized] private List<Mesh> _meshes = new List<Mesh>();

        /// <param name="materialFor">面の種類から材質を選ぶ。</param>
        public static RoadView Create(
            Transform parent, Road road, RoadShape shape, RoadType type, MeshQuality quality,
            Func<SurfaceKind, Material> materialFor)
        {
            RoadMesh[] levels = Enumerable.Range(0, LevelCount)
                .Select(level => RoadMeshBuilder.Build(shape, type, road.Ranges, quality.AtLevel(level)))
                .ToArray();
            GameObject root = CreateObject($"道路 {road.Id}", parent);
            root.transform.localPosition = levels[0].Origin.ToVector3();
            var view = root.AddComponent<RoadView>();
            for (int i = 0; i < levels[0].Chunks.Count; i++)
            {
                view.AddChunk(levels.Select(level => level.Chunks[i]).ToArray(), materialFor);
            }

            return view;
        }

        public void Remove()
        {
            foreach (Mesh mesh in _meshes)
            {
                Destroy(mesh, Application.isPlaying);
            }

            _meshes.Clear();
            Destroy(gameObject, Application.isPlaying);
        }

        private void AddChunk(RoadMeshChunk[] levels, Func<SurfaceKind, Material> materialFor)
        {
            GameObject chunk = CreateObject($"{levels[0].StartDistance:F0} m", transform);
            var lods = new LOD[LevelCount];
            for (int i = 0; i < LevelCount; i++)
            {
                GameObject level = CreateObject($"粗さ {i}", chunk.transform);
                level.AddComponent<MeshFilter>().sharedMesh = Keep(RoadMeshConverter.ToMesh(levels[i], true));
                var renderer = level.AddComponent<MeshRenderer>();
                renderer.sharedMaterials = levels[i].Parts.Select(part => materialFor(part.Surface)).ToArray();
                lods[i] = new LOD((LevelCount - 1 - i) * 0.1f, new Renderer[] { renderer });
            }

            var group = chunk.AddComponent<LODGroup>();
            group.SetLODs(lods);
            group.RecalculateBounds();

            // 切り替えは画面に占める高さで決まるので、大きさと距離から求める。最後の形は、遠くても消さない。
            lods[0].screenRelativeTransitionHeight = Mathf.Min(1, HeightAt(group.size, FirstSwitch));
            lods[1].screenRelativeTransitionHeight = Mathf.Min(
                lods[0].screenRelativeTransitionHeight * 0.9f, HeightAt(group.size, SecondSwitch));
            group.SetLODs(lods);
        }

        private Mesh Keep(Mesh mesh)
        {
            mesh.hideFlags = Generated;
            _meshes.Add(mesh);
            return mesh;
        }

        private static float HeightAt(float size, float distance) => size / (2 * distance * HalfViewTangent);

        private static GameObject CreateObject(string name, Transform parent)
        {
            var created = new GameObject(name) { hideFlags = Generated, layer = parent.gameObject.layer };
            created.transform.SetParent(parent, false);
            return created;
        }

        private static void Destroy(Object target, bool isPlaying)
        {
            if (isPlaying)
            {
                Object.Destroy(target);
            }
            else
            {
                DestroyImmediate(target);
            }
        }
    }
}
