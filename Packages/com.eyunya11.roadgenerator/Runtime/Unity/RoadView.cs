using System;
using RoadGenerator.Core;
using UnityEngine;

namespace RoadGenerator.UnityRuntime
{
    /// <summary>道路1本分の表示。シーンには保存しない。</summary>
    [ExecuteAlways]
    [AddComponentMenu("")]
    internal sealed class RoadView : GeneratedView
    {
        public int RoadId { get; private set; }

        /// <summary>交差点と横断歩道から決まる、メッシュへの注文。</summary>
        public RoadExtras Extras { get; private set; } = RoadExtras.None;

        /// <param name="extras">交差点と横断歩道から決まる、メッシュへの注文。</param>
        /// <param name="materialFor">面の種類から材質を選ぶ。</param>
        /// <param name="models">置く物のモデル。null なら、何も置かない。</param>
        /// <param name="ages">信号の灯器の新旧。</param>
        /// <param name="isPreview">仮の表示なら、すばやく作れるように、細かい形だけにする。</param>
        public static void Create(
            Transform parent, Road road, RoadShape shape, RoadType type, RoadExtras extras,
            MeshQuality quality, SignalAge ages, Func<SurfaceKind, Material> materialFor, RoadObjectSet models,
            bool hasCollider, bool isPreview)
        {
            (RoadView view, Vec3 origin) = Create<RoadView>(
                $"道路 {road.Id}", parent, level => RoadMeshBuilder.Build(shape, type, road.Ranges, level, extras), quality,
                materialFor, hasCollider, isPreview);
            view.RoadId = road.Id;
            view.Extras = extras;
            if (models == null)
            {
                return;
            }

            foreach (PlacedObject item in RoadObjectPlacer.Place(shape, type, road.Ranges, quality, extras))
            {
                GameObject model = models.For(item.Kind);
                if (model != null)
                {
                    view.AddObject(item.Kind.ToString(), model, item.Position - origin, item.ToRoad, hasCollider);
                }
            }

            foreach (PlacedCrosswalk crosswalk in extras.Crosswalks)
            {
                int id = crosswalk.Id;
                view.AddObjects(
                    JunctionObjects.PlaceAt(crosswalk, shape, type, road.Ranges, quality, ages), models, origin,
                    hasCollider,
                    (signals, item) => IsForWalkers(item)
                        ? signals?.WalkAtCrosswalk(id) ?? SignalLight.Red
                        : signals?.CarAtCrosswalk(id) ?? SignalLight.Green);
            }
        }
    }
}
