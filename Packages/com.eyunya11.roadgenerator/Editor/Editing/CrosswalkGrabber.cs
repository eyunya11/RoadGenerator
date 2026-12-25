using System;
using System.Collections.Generic;
using System.Linq;
using RoadGenerator.Core;
using RoadGenerator.UnityRuntime;
using UnityEditor;
using UnityEngine;

namespace RoadGenerator.UnityEditorTools
{
    /// <summary>道路の途中の横断歩道をつかんで、道路に沿って動かす操作。</summary>
    internal sealed class CrosswalkGrabber : IGrabber
    {
        private const double SameDistance = 1e-6;
        private const double Step = 0.5;

        private readonly RoadDrawingTool _tool;

        // つかんでいる横断歩道。つかんでいなければ0。
        private int _id;
        private Vector2 _mouse;

        // つかんだ所の、画面での位置。マウスの位置を使うと、つかんだ瞬間に飛ぶ。
        private Vector2 _position;
        private bool _isFree;

        public CrosswalkGrabber(RoadDrawingTool tool) => _tool = tool;

        public bool IsGrabbing => _id != 0;

        public EditPreview Preview { get; private set; }

        /// <summary>動かしている横断歩道。まだ動いていなければ、元のもの。つかんでいなければ null。</summary>
        public RoadCrosswalk Moved => (Preview?.Network ?? Component.Network).FindCrosswalk(_id);

        private RoadNetworkComponent Component => _tool.Component;

        /// <summary>つかめる横断歩道。道路を1本だけ選んでいなければ空。</summary>
        public static IEnumerable<RoadCrosswalk> CrosswalksOf(RoadNetwork network, RoadSelection selection) =>
            selection.RoadIds.Count == 1 && selection.Points.Count == 0
                ? network.Crosswalks.Where(crosswalk => crosswalk.RoadId == selection.RoadIds.First())
                : Enumerable.Empty<RoadCrosswalk>();

        /// <summary>印を出す位置。道路の形を作れなければ null。</summary>
        public static Vec3? PositionOf(RoadIndex index, RoadCrosswalk crosswalk) =>
            index.Shape(crosswalk.RoadId) is RoadShape shape
                ? shape.PointAt(Math.Max(0, Math.Min(shape.Length, crosswalk.Distance))).Position : (Vec3?)null;

        /// <param name="mouse">押したときの、マウスの位置。</param>
        public void Begin(RoadCrosswalk crosswalk, Vector2 mouse)
        {
            _id = crosswalk.Id;
            _mouse = mouse;
            _position = HandleUtility.WorldToGUIPoint(
                Component.transform.TransformPoint(PositionOf(Component.Index, crosswalk).Value.ToVector3()));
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
            RoadCrosswalk crosswalk = Component.Network.FindCrosswalk(_id);
            RoadShape shape = crosswalk == null ? null : Component.Index.Shape(crosswalk.RoadId);
            if (shape == null)
            {
                Cancel();
                return;
            }

            double aimed = RangeEditing.DistanceAt(shape, 0, SceneAim.RayAt(Component, _position));
            double? to = RoadEditing.NearestCrosswalk(
                Component.Index, crosswalk.RoadId, _isFree ? aimed : Math.Round(aimed / Step) * Step, _id);
            if (to == null || Math.Abs(to.Value - crosswalk.Distance) <= SameDistance)
            {
                Preview = null;
                Component.EndPreview();
                return;
            }

            Preview = RoadEditing.Preview(
                Component.Network, Component.TypeSource, editor => editor.MoveCrosswalk(_id, to.Value));
            Component.ShowPreview(Preview.Network, Preview.ChangedRoadIds);
        }

        public void Drop()
        {
            Component.EndPreview();
            if (Preview != null)
            {
                int id = _id;
                double distance = Moved.Distance;
                _tool.Commit("横断歩道を動かす", editor => editor.MoveCrosswalk(id, distance));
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

        private void Clear()
        {
            _id = 0;
            Preview = null;
        }
    }
}
