using RoadGenerator.Core;
using RoadGenerator.UnityRuntime;
using UnityEditor;
using UnityEngine;

namespace RoadGenerator.UnityEditorTools
{
    /// <summary>マウスが指している所を、道路網から見た位置で求める。</summary>
    internal static class SceneAim
    {
        private const float ReachPixels = 9;

        /// <summary>地平線の近くを指したときに、果てしなく遠くへ点を置かないための上限（m）。</summary>
        private const double FarthestGround = 5000;

        private const float PastRoad = 0.01f;

        /// <summary>光線が当たる、重なった道路の数の上限。</summary>
        private const int MostRoads = 100;

        /// <param name="mouse">Sceneの画面での、マウスの位置。描いている途中にだけ呼べる。</param>
        /// <returns>空を指していて、地面も道路もなければ null。</returns>
        public static SnapQuery Read(RoadNetworkComponent component, Vector2 mouse)
        {
            Transform network = component.transform;
            UnityEngine.Ray world = HandleUtility.GUIPointToWorldRay(mouse);
            var ray = new Ray3(
                network.InverseTransformPoint(world.origin).ToVec3(),
                network.InverseTransformVector(world.direction).ToVec3());
            if (!TryFindGround(component, world, ray, out Vec3 ground))
            {
                if (!component.Index.TryPick(ray, out RoadHit hit))
                {
                    return null;
                }

                ground = ray.PointAt(hit.RayDistance);
            }

            Vector3 at = network.TransformPoint(ground.ToVector3());
            Vector3 side = Camera.current.transform.right;
            float pixels = (HandleUtility.WorldToGUIPoint(at + side) - HandleUtility.WorldToGUIPoint(at)).magnitude;
            return new SnapQuery
            {
                Ray = ray,
                Ground = ground,
                Reach = network.InverseTransformVector(side * (ReachPixels / pixels)).magnitude,
                IsOrthographic = Camera.current.orthographic,
            };
        }

        /// <summary>シーンの当たり判定のうち、道路でないものを探す。なければ、道路網の高さ0の面を使う。</summary>
        private static bool TryFindGround(
            RoadNetworkComponent component, UnityEngine.Ray world, Ray3 ray, out Vec3 ground)
        {
            Physics.SyncTransforms();
            PhysicsScene physics = component.gameObject.scene.GetPhysicsScene();
            Vector3 from = world.origin;
            for (int i = 0; i < MostRoads && physics.Raycast(
                from, world.direction, out RaycastHit hit, Mathf.Infinity, Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore); i++)
            {
                if (!RoadNetworkComponent.IsRoad(hit.collider))
                {
                    ground = component.transform.InverseTransformPoint(hit.point).ToVec3();
                    return true;
                }

                from = hit.point + world.direction * PastRoad;
            }

            double distance = -ray.Origin.Y / ray.Direction.Y;
            ground = ray.PointAt(distance);
            return distance > 0 && distance < FarthestGround;
        }
    }
}
