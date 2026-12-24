using RoadGenerator.Core;
using UnityEngine;

namespace RoadGenerator.UnityRuntime
{
    /// <summary>CoreとUnityの位置の変換。</summary>
    public static class VectorConversion
    {
        public static Vector3 ToVector3(this Vec3 value) => new Vector3((float)value.X, (float)value.Y, (float)value.Z);

        public static Vec3 ToVec3(this Vector3 value) => new Vec3(value.x, value.y, value.z);
    }
}
