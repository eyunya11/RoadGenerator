using System;
using System.Collections.Generic;
using System.Linq;
using RoadGenerator.Core;
using UnityEngine;
using Object = UnityEngine.Object;

namespace RoadGenerator.UnityRuntime
{
    /// <summary>道路と交差点の表示の、共通の部分。シーンには保存しない。</summary>
    internal abstract class GeneratedView : MonoBehaviour
    {
        protected const HideFlags Generated = HideFlags.DontSaveInEditor | HideFlags.DontSaveInBuild
            | HideFlags.HideInHierarchy | HideFlags.NotEditable;

        private const int LevelCount = 3;

        // 粗い形に切り替える距離（m、視野角60度のとき）。形のずれが、画面の1画素くらいに収まる。
        private const float FirstSwitch = 150;
        private const float SecondSwitch = 500;
        private const float HalfViewTangent = 0.57735f;

        // 複製した道路網の表示は、元のメッシュを指す。消してよいのは自分で作ったものだけなので、写さない。
        [NonSerialized] private List<Mesh> _meshes = new List<Mesh>();

        // 灯器と、その色の読み方。
        [NonSerialized] private List<(SignalHead Head, Func<RoadSignals, SignalLight> Light)> _heads =
            new List<(SignalHead Head, Func<RoadSignals, SignalLight> Light)>();

        /// <summary>信号の灯器があるか。</summary>
        public bool HasSignals => _heads.Count > 0;

        /// <summary>編集を決める前の、仮の表示か。</summary>
        public bool IsPreview { get; private set; }

        /// <summary>消したあとで、まだ部品だけが残っているか。</summary>
        public bool IsRemoved { get; private set; }

        public void Remove()
        {
            // 再生中の Destroy で消えるのは、フレームの終わり。一時停止中は、再開するまで残る。
            IsRemoved = true;
            gameObject.SetActive(false);
            Remove(gameObject);
        }

        /// <summary>灯器を、今の色にする。</summary>
        /// <param name="signals">null なら、番の1つ目を青にして見せる。</param>
        public void ShowSignals(RoadSignals signals)
        {
            double seconds = signals?.Seconds ?? 0;
            foreach ((SignalHead head, Func<RoadSignals, SignalLight> lightOf) in _heads)
            {
                if (head != null)
                {
                    SignalLight light = lightOf(signals);
                    head.Show(light, RoadSignals.IsLit(light, seconds));
                }
            }
        }

        /// <param name="build">画質を渡すと、その細かさのメッシュを作る。区切りの数は、画質が違っても同じ。</param>
        /// <param name="materialFor">面の種類から材質を選ぶ。</param>
        /// <param name="isPreview">仮の表示なら、すばやく作れるように、細かい形だけにする。</param>
        /// <returns>作った表示と、その原点。</returns>
        protected static (T View, Vec3 Origin) Create<T>(
            string name, Transform parent, Func<MeshQuality, RoadMesh> build, MeshQuality quality,
            Func<SurfaceKind, Material> materialFor, bool hasCollider, bool isPreview)
            where T : GeneratedView
        {
            RoadMesh[] levels = Enumerable.Range(0, isPreview ? 1 : LevelCount)
                .Select(level => build(quality.AtLevel(level))).ToArray();
            MeshQuality collisionQuality = MeshQuality.Collision;
            collisionQuality.ChunkLength = quality.ChunkLength;
            RoadMesh collision = hasCollider ? build(collisionQuality) : null;
            GameObject root = CreateObject(isPreview ? "仮の" + name : name, parent);
            root.transform.localPosition = levels[0].Origin.ToVector3();
            T view = root.AddComponent<T>();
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

            return (view, levels[0].Origin);
        }

        /// <summary>標識や信号を置き、灯器を番の1つ目の色にする。</summary>
        /// <param name="origin">この表示の原点。</param>
        /// <param name="lightOf">灯器の色の読み方。渡される信号は、null のことがある。</param>
        protected void AddObjects(
            IEnumerable<JunctionObject> items, RoadObjectSet models, Vec3 origin, bool hasCollider,
            Func<RoadSignals, JunctionObject, SignalLight> lightOf)
        {
            foreach (JunctionObject item in items)
            {
                GameObject model = models.For(item.Kind);
                if (model == null)
                {
                    continue;
                }

                GameObject added = AddObject(
                    item.Kind.ToString(), model, item.Position - origin, item.Facing, hasCollider);
                if (item.Mouth >= 0 && added.TryGetComponent(out SignalHead head))
                {
                    _heads.Add((head, signals => lightOf(signals, item)));
                }
            }

            ShowSignals(null);
        }

        protected static bool IsForWalkers(JunctionObject item) =>
            item.Kind == JunctionObjectKind.WalkSignal || item.Kind == JunctionObjectKind.OldWalkSignal;

        /// <summary>モデルの写しを置く。</summary>
        /// <param name="position">この表示の原点から見た、根元の位置。</param>
        /// <param name="forward">モデルのZ軸を向ける向き。</param>
        protected GameObject AddObject(string name, GameObject model, Vec3 position, Vec2 forward, bool hasCollider)
        {
            GameObject added = Instantiate(model, transform, false);
            added.name = name;
            added.transform.localPosition = position.ToVector3();
            added.transform.localRotation =
                Quaternion.LookRotation(new Vector3((float)forward.X, 0, (float)forward.Z)) * model.transform.localRotation;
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

            return added;
        }

        // プレハブを元に戻したときなど、Remove を通らずに消えることもある。
        protected void OnDestroy()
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
