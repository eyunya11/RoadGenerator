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

        /// <summary>点を指しているとみなす距離。Coreの、点に吸い付く距離と合わせる。</summary>
        private const float PointPixels = ReachPixels * 1.3f;

        /// <summary>地平線の近くを指したときに、果てしなく遠くへ点を置かないための上限（m）。</summary>
        private const double FarthestGround = 5000;

        private const float PastRoad = 0.01f;

        /// <summary>光線が当たる、重なった道路の数の上限。</summary>
        private const int MostRoads = 100;

        /// <param name="mouse">Sceneの画面での、マウスの位置。描いている途中にだけ呼べる。</param>
        /// <returns>空を指していて、地面も道路もなければ null。</returns>
        public static SnapQuery Read(RoadNetworkComponent component, Vector2 mouse)
        {
            Ray3 ray = RayFrom(component, mouse, out UnityEngine.Ray world);
            if (!TryFindGround(component, world, ray, out Vec3 ground))
            {
                if (!component.Index.TryPick(ray, out RoadHit hit))
                {
                    return null;
                }

                ground = ray.PointAt(hit.RayDistance);
            }

            return Create(component, ray, ground);
        }

        /// <summary>地面の代わりに、決まった高さの面を使う。</summary>
        /// <param name="mouse">Sceneの画面での位置。描いている途中にだけ呼べる。</param>
        /// <param name="height">道路網から見た高さ。</param>
        /// <returns>面に当たらなければ null。</returns>
        public static SnapQuery ReadAt(RoadNetworkComponent component, Vector2 mouse, double height)
        {
            Ray3 ray = RayFrom(component, mouse, out _);
            return TryHitPlane(ray, height, out Vec3 ground) ? Create(component, ray, ground) : null;
        }

        /// <summary>画面での位置から奥へ伸びる光線。描いている途中にだけ呼べる。</summary>
        public static Ray3 RayAt(RoadNetworkComponent component, Vector2 mouse) => RayFrom(component, mouse, out _);

        /// <summary>そこにあるものに吸い付く距離（m）。画面での距離がいつも同じになる。</summary>
        public static double ReachAt(RoadNetworkComponent component, Vec3 position)
        {
            Transform network = component.transform;
            Vector3 at = network.TransformPoint(position.ToVector3());
            Vector3 side = Camera.current.transform.right;
            float pixels = (HandleUtility.WorldToGUIPoint(at + side) - HandleUtility.WorldToGUIPoint(at)).magnitude;
            return network.InverseTransformVector(side * (ReachPixels / pixels)).magnitude;
        }

        /// <summary>マウスが、点の印を指しているか。</summary>
        public static bool IsOn(RoadNetworkComponent component, Vec3 position, Vector2 mouse) =>
            PixelsTo(component, position, mouse) <= PointPixels;

        /// <summary>マウスから点までの、画面での距離。カメラより後ろの点は、果てしなく遠いものとする。</summary>
        public static float PixelsTo(RoadNetworkComponent component, Vec3 position, Vector2 mouse)
        {
            Vector3 point = HandleUtility.WorldToGUIPointWithDepth(
                component.transform.TransformPoint(position.ToVector3()));
            return point.z < 0 ? float.PositiveInfinity : ((Vector2)point - mouse).magnitude;
        }

        private static Ray3 RayFrom(RoadNetworkComponent component, Vector2 mouse, out UnityEngine.Ray world)
        {
            world = HandleUtility.GUIPointToWorldRay(mouse);
            return new Ray3(
                component.transform.InverseTransformPoint(world.origin).ToVec3(),
                component.transform.InverseTransformVector(world.direction).ToVec3());
        }

        private static SnapQuery Create(RoadNetworkComponent component, Ray3 ray, Vec3 ground) => new SnapQuery
        {
            Ray = ray,
            Ground = ground,
            Reach = ReachAt(component, ground),
            IsOrthographic = Camera.current.orthographic,
        };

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

            return TryHitPlane(ray, 0, out ground);
        }

        private static bool TryHitPlane(Ray3 ray, double height, out Vec3 ground)
        {
            double distance = (height - ray.Origin.Y) / ray.Direction.Y;
            ground = ray.PointAt(distance);
            return distance > 0 && distance < FarthestGround;
        }
    }
}
