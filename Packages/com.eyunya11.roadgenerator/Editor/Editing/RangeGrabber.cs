using System;
using RoadGenerator.Core;
using RoadGenerator.UnityRuntime;
using UnityEditor;
using UnityEngine;

namespace RoadGenerator.UnityEditorTools
{
    /// <summary>場所ごとの変更の端をつかんで、範囲を伸び縮みさせる操作。</summary>
    internal sealed class RangeGrabber : IGrabber
    {
        private const double SameDistance = 1e-6;

        private readonly RoadDrawingTool _tool;
        private Vector2 _mouse;

        // つかんだ所の、画面での位置。マウスの位置を使うと、つかんだ瞬間に端が飛ぶ。
        private Vector2 _position;
        private bool _isFree;
        private RoadRange _moved;

        public RangeGrabber(RoadDrawingTool tool) => _tool = tool;

        /// <summary>つかんでいる端。つかんでいなければ null。</summary>
        public RangeHandle Handle { get; private set; }

        public bool IsGrabbing => Handle != null;

        public EditPreview Preview { get; private set; }

        private RoadNetworkComponent Component => _tool.Component;

        /// <param name="mouse">押したときの、マウスの位置。</param>
        public void Begin(RangeHandle handle, Vector2 mouse)
        {
            Handle = handle;
            _mouse = mouse;
            _position = HandleUtility.WorldToGUIPoint(
                Component.transform.TransformPoint(handle.Position.ToVector3()));
        }

        public void Move(Vector2 mouse, bool isFree, bool isSlow)
        {
            _position += (mouse - _mouse) * (isSlow ? RoadGrabber.SlowShare : 1);
            _mouse = mouse;
            _isFree = isFree || isSlow;
        }

        public void Move(bool isFree, bool isSlow) => Move(_mouse, isFree, isSlow);

        public void Refresh()
        {
            RoadShape shape = Component.Index.Shape(Handle.RoadId);
            Road road = Component.Network.FindRoad(Handle.RoadId);
            if (shape == null || Handle.Index >= road.Ranges.Count)
            {
                Cancel();
                return;
            }

            double aimed = RangeEditing.DistanceAt(shape, Handle.Offset, SceneAim.RayAt(Component, _position));
            double reach = SceneAim.ReachAt(Component, RangeEditing.PointAt(shape, aimed, Handle.Offset));
            double to = RangeEditing.MoveTo(shape, road, Handle.Index, Handle.IsStart, aimed, reach, _isFree);
            RoadRange range = road.Ranges[Handle.Index];
            if (Math.Abs(to - (Handle.IsStart ? range.Start : range.End)) <= SameDistance)
            {
                Preview = null;
                Component.EndPreview();
                return;
            }

            _moved = range.Clone();
            if (Handle.IsStart)
            {
                _moved.Start = to;
            }
            else
            {
                _moved.End = to;
            }

            Preview = RoadEditing.Preview(Component.Network, Component.TypeSource, Edit);
            Component.ShowPreview(Preview.Network, Preview.ChangedRoadIds);
        }

        public void Drop()
        {
            Component.EndPreview();
            if (Preview != null)
            {
                _tool.Commit("範囲を伸び縮みさせる", Edit);
            }

            Clear();
        }

        public void Cancel()
        {
            if (Component != null)
            {
                Component.EndPreview();
            }

            Clear();
        }

        private EditResult Edit(RoadNetworkEditor editor) =>
            editor.ChangeRange(Handle.RoadId, Handle.Index, _moved);

        private void Clear()
        {
            Handle = null;
            Preview = null;
        }
    }
}
