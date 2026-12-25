using System;
using RoadGenerator.Core;
using UnityEngine;

namespace RoadGenerator.UnityRuntime
{
    /// <summary>交差点1つ分の表示。シーンには保存しない。</summary>
    [ExecuteAlways]
    [AddComponentMenu("")]
    internal sealed class JunctionView : GeneratedView
    {
        /// <summary>表示している交差点。</summary>
        public Junction Junction { get; private set; }

        /// <param name="index"><paramref name="junction"/> を求めたもの。</param>
        /// <param name="materialFor">面の種類から材質を選ぶ。</param>
        /// <param name="modelFor">置く物のモデルを選ぶ。null なら、何も置かない。</param>
        /// <param name="isPreview">仮の表示なら、すばやく作れるように、細かい形だけにする。</param>
        public static void Create(
            Transform parent, RoadIndex index, Junction junction, MeshQuality quality, StopSignStyle signs,
            Func<SurfaceKind, Material> materialFor, Func<JunctionObjectKind, GameObject> modelFor,
            bool hasCollider, bool isPreview)
        {
            (JunctionView view, Vec3 origin) = Create<JunctionView>(
                $"交差点 {junction.Id}", parent, level => JunctionMeshBuilder.Build(index, junction, level), quality,
                materialFor, hasCollider, isPreview);
            view.Junction = junction;
            if (modelFor == null)
            {
                return;
            }

            foreach (JunctionObject item in JunctionObjects.Place(junction, quality, signs))
            {
                GameObject model = modelFor(item.Kind);
                if (model != null)
                {
                    view.AddObject(item.Kind.ToString(), model, item.Position - origin, item.Facing, hasCollider);
                }
            }
        }
    }
}
