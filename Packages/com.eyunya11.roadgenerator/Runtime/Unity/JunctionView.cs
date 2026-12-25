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
        /// <param name="isPreview">仮の表示なら、すばやく作れるように、細かい形だけにする。</param>
        public static void Create(
            Transform parent, RoadIndex index, Junction junction, MeshQuality quality,
            Func<SurfaceKind, Material> materialFor, bool hasCollider, bool isPreview)
        {
            (JunctionView view, _) = Create<JunctionView>(
                $"交差点 {junction.Id}", parent, level => JunctionMeshBuilder.Build(index, junction, level), quality,
                materialFor, hasCollider, isPreview);
            view.Junction = junction;
        }
    }
}
