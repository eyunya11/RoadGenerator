using RoadGenerator.Core;
using RoadGenerator.UnityRuntime;
using UnityEditor;
using UnityEngine;

namespace RoadGenerator.UnityEditorTools
{
    /// <summary>囲んで選ぶための、画面の上の四角。</summary>
    internal sealed class SelectionBox
    {
        private readonly Vector2 _start;

        public SelectionBox(Vector2 start) => _start = End = start;

        /// <summary>マウスの位置。</summary>
        public Vector2 End { get; set; }

        public Rect Area
        {
            get
            {
                Vector2 corner = Vector2.Min(_start, End);
                return new Rect(corner, Vector2.Max(_start, End) - corner);
            }
        }

        /// <summary>画面で四角の中に見えるか。カメラの後ろの点は、中に入れない。</summary>
        public bool Contains(RoadNetworkComponent component, Vec3 position)
        {
            Vector3 seen = HandleUtility.WorldToGUIPointWithDepth(
                component.transform.TransformPoint(position.ToVector3()));
            return seen.z > 0 && Area.Contains((Vector2)seen);
        }
    }
}
