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
        /// <param name="models">置く物のモデル。null なら、何も置かない。</param>
        /// <param name="ages">交差点で決めていないときの、信号の灯器の新旧。</param>
        /// <param name="isPreview">仮の表示なら、すばやく作れるように、細かい形だけにする。</param>
        public static void Create(
            Transform parent, RoadIndex index, Junction junction, MeshQuality quality, StopSignStyle signs,
            SignalAge ages, Func<SurfaceKind, Material> materialFor, RoadObjectSet models,
            bool hasCollider, bool isPreview)
        {
            (JunctionView view, Vec3 origin) = Create<JunctionView>(
                $"交差点 {junction.Id}", parent, level => JunctionMeshBuilder.Build(index, junction, level), quality,
                materialFor, hasCollider, isPreview);
            view.Junction = junction;
            if (models == null)
            {
                return;
            }

            SignalPlan plan = SignalPlan.Create(junction);
            view.AddObjects(
                JunctionObjects.Place(junction, quality, signs, ages), models, origin, hasCollider,
                (signals, item) => IsForWalkers(item)
                    ? signals?.WalkAt(junction.Id, item.Mouth) ?? plan.WalkAt(item.Mouth, 0)
                    : signals?.CarAt(junction.Id, item.Mouth) ?? plan.CarAt(item.Mouth, 0));
        }
    }
}
