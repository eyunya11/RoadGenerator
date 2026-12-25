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
        /// <param name="modelFor">置く物のモデルを選ぶ。null なら、何も置かない。</param>
        /// <param name="isPreview">仮の表示なら、すばやく作れるように、細かい形だけにする。</param>
        public static void Create(
            Transform parent, Road road, RoadShape shape, RoadType type, RoadExtras extras,
            MeshQuality quality, Func<SurfaceKind, Material> materialFor, Func<RoadObjectKind, GameObject> modelFor,
            bool hasCollider, bool isPreview)
        {
            (RoadView view, Vec3 origin) = Create<RoadView>(
                $"道路 {road.Id}", parent, level => RoadMeshBuilder.Build(shape, type, road.Ranges, level, extras), quality,
                materialFor, hasCollider, isPreview);
            view.RoadId = road.Id;
            view.Extras = extras;
            if (modelFor == null)
            {
                return;
            }

            foreach (PlacedObject item in RoadObjectPlacer.Place(shape, type, road.Ranges, quality, extras))
            {
                GameObject model = modelFor(item.Kind);
                if (model != null)
                {
                    view.AddObject(item.Kind.ToString(), model, item.Position - origin, item.ToRoad, hasCollider);
                }
            }
        }
    }
}
