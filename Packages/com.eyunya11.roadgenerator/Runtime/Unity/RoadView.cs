using System;
using System.Collections.Generic;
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

        /// <summary>交差点に入るので、作らなかった区間。</summary>
        public IReadOnlyList<RoadGap> Gaps { get; private set; } = Array.Empty<RoadGap>();

        /// <param name="gaps">交差点に入るので、作らない区間。</param>
        /// <param name="materialFor">面の種類から材質を選ぶ。</param>
        /// <param name="modelFor">置く物のモデルを選ぶ。null なら、何も置かない。</param>
        /// <param name="isPreview">仮の表示なら、すばやく作れるように、細かい形だけにする。</param>
        public static void Create(
            Transform parent, Road road, RoadShape shape, RoadType type, IReadOnlyList<RoadGap> gaps,
            MeshQuality quality, Func<SurfaceKind, Material> materialFor, Func<RoadObjectKind, GameObject> modelFor,
            bool hasCollider, bool isPreview)
        {
            var extras = new RoadExtras(gaps, Array.Empty<RoadMark>());
            (RoadView view, Vec3 origin) = Create<RoadView>(
                $"道路 {road.Id}", parent, level => RoadMeshBuilder.Build(shape, type, road.Ranges, level, extras), quality,
                materialFor, hasCollider, isPreview);
            view.RoadId = road.Id;
            view.Gaps = gaps;
            if (modelFor == null)
            {
                return;
            }

            foreach (PlacedObject item in RoadObjectPlacer.Place(shape, type, road.Ranges, quality, extras))
            {
                GameObject model = modelFor(item.Kind);
                if (model != null)
                {
                    view.AddObject(item, model, origin, hasCollider);
                }
            }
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
    }
}
