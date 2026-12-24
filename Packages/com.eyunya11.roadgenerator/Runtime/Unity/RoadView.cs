using System;
using System.Collections.Generic;
using System.Linq;
using RoadGenerator.Core;
using UnityEngine;
using Object = UnityEngine.Object;

namespace RoadGenerator.UnityRuntime
{
    /// <summary>道路1本分の表示。シーンには保存しない。</summary>
    [ExecuteAlways]
    [AddComponentMenu("")]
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

        public int RoadId { get; private set; }

        /// <summary>編集を決める前の、仮の表示か。</summary>
        public bool IsPreview { get; private set; }

        /// <summary>消したあとで、まだ部品だけが残っているか。</summary>
        public bool IsRemoved { get; private set; }

        /// <param name="materialFor">面の種類から材質を選ぶ。</param>
        /// <param name="modelFor">置く物のモデルを選ぶ。null なら、何も置かない。</param>
        /// <param name="isPreview">仮の表示なら、すばやく作れるように、細かい形だけにして当たり判定も付けない。</param>
        public static RoadView Create(
            Transform parent, Road road, RoadShape shape, RoadType type, MeshQuality quality,
            Func<SurfaceKind, Material> materialFor, Func<RoadObjectKind, GameObject> modelFor,
            bool hasCollider, bool isPreview)
        {
            hasCollider &= !isPreview;
            RoadMesh[] levels = Enumerable.Range(0, isPreview ? 1 : LevelCount)
                .Select(level => RoadMeshBuilder.Build(shape, type, road.Ranges, quality.AtLevel(level)))
                .ToArray();
            MeshQuality collisionQuality = MeshQuality.Collision;
            collisionQuality.ChunkLength = quality.ChunkLength;
            RoadMesh collision = hasCollider
                ? RoadMeshBuilder.Build(shape, type, road.Ranges, collisionQuality)
                : null;
            GameObject root = CreateObject(isPreview ? $"仮の道路 {road.Id}" : $"道路 {road.Id}", parent);
            root.transform.localPosition = levels[0].Origin.ToVector3();
            var view = root.AddComponent<RoadView>();
            view.RoadId = road.Id;
            view.IsPreview = isPreview;
            for (int i = 0; i < levels[0].Chunks.Count; i++)
            {
                GameObject chunk = view.AddChunk(levels.Select(level => level.Chunks[i]).ToArray(), materialFor);
                if (hasCollider)
                {
                    chunk.AddComponent<MeshCollider>().sharedMesh =
                        view.Keep(RoadMeshConverter.ToMesh(collision.Chunks[i], false));
                }
            }

            if (modelFor != null)
            {
                foreach (PlacedObject item in RoadObjectPlacer.Place(shape, type, road.Ranges, quality))
                {
                    GameObject model = modelFor(item.Kind);
                    if (model != null)
                    {
                        view.AddObject(item, model, levels[0].Origin, hasCollider);
                    }
                }
            }

            return view;
        }

        public void Remove()
        {
            // 再生中の Destroy で消えるのは、フレームの終わり。一時停止中は、再開するまで残る。
            IsRemoved = true;
            gameObject.SetActive(false);
            Remove(gameObject);
        }

        // プレハブを元に戻したときなど、Remove を通らずに消えることもある。
        private void OnDestroy()
        {
            foreach (Mesh mesh in _meshes)
            {
                Remove(mesh);
            }

            _meshes.Clear();
        }

        private GameObject AddChunk(RoadMeshChunk[] levels, Func<SurfaceKind, Material> materialFor)
        {
            GameObject chunk = CreateObject($"{levels[0].StartDistance:F0} m", transform);
            var lods = new LOD[levels.Length];
            for (int i = 0; i < levels.Length; i++)
            {
                GameObject level = CreateObject($"粗さ {i}", chunk.transform);
                level.AddComponent<MeshFilter>().sharedMesh = Keep(RoadMeshConverter.ToMesh(levels[i], true));
                var renderer = level.AddComponent<MeshRenderer>();
                renderer.sharedMaterials = levels[i].Parts.Select(part => materialFor(part.Surface)).ToArray();
                lods[i] = new LOD((LevelCount - 1 - i) * 0.1f, new Renderer[] { renderer });
            }

            if (levels.Length < LevelCount)
            {
                return chunk;
            }

            var group = chunk.AddComponent<LODGroup>();
            group.SetLODs(lods);
            group.RecalculateBounds();

            // 切り替えは画面に占める高さで決まるので、大きさと距離から求める。最後の形は、遠くても消さない。
            lods[0].screenRelativeTransitionHeight = Mathf.Min(1, HeightAt(group.size, FirstSwitch));
            lods[1].screenRelativeTransitionHeight = Mathf.Min(
                lods[0].screenRelativeTransitionHeight * 0.9f, HeightAt(group.size, SecondSwitch));
            group.SetLODs(lods);
            return chunk;
        }

        private void AddObject(PlacedObject item, GameObject model, Vec3 origin, bool hasCollider)
        {
            GameObject added = Instantiate(model, transform, false);
            added.name = item.Kind.ToString();
            var toRoad = new Vector3((float)item.ToRoad.X, 0, (float)item.ToRoad.Z);
            added.transform.localPosition = (item.Position - origin).ToVector3();
            added.transform.localRotation = Quaternion.LookRotation(toRoad) * model.transform.localRotation;
            foreach (Transform part in added.GetComponentsInChildren<Transform>(true))
            {
                part.gameObject.hideFlags = Generated;
                part.gameObject.layer = gameObject.layer;
            }

            if (!hasCollider)
            {
                foreach (Collider part in added.GetComponentsInChildren<Collider>(true))
                {
                    part.enabled = false;
                }
            }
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

        private static void Remove(Object target)
        {
            if (Application.isPlaying)
            {
                Destroy(target);
            }
            else
            {
                DestroyImmediate(target);
            }
        }
    }
}
