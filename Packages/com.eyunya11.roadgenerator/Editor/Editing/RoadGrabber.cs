using RoadGenerator.Core;
using RoadGenerator.UnityRuntime;
using UnityEditor;
using UnityEngine;

namespace RoadGenerator.UnityEditorTools
{
    /// <summary>道路をつかんで動かす操作。離すまでは、仮の表示だけを変える。</summary>
    internal sealed class RoadGrabber
    {
        private const float SlowShare = 1f / 8;
        private const double SamePoint = 1e-6;

        private readonly RoadDrawingTool _tool;
        private Vector2 _mouse;

        // つかんだ所の、画面での位置。マウスの位置を使うと、つかんだ瞬間と、Ctrlを離した瞬間に点が飛ぶ。
        private Vector2 _position;
        private bool _isFree;
        private Vec3 _to;

        public RoadGrabber(RoadDrawingTool tool) => _tool = tool;

        /// <summary>つかんでいる所。つかんでいなければ null。</summary>
        public RoadGrip Grip { get; private set; }

        /// <summary>離したときのできあがり。まだ動いていなければ null。</summary>
        public EditPreview Preview { get; private set; }

        /// <summary>吸い付いた所。吸い付かないものをつかんでいれば null。</summary>
        public SnapResult Snap { get; private set; }

        /// <summary>選んだものを、まとめて動かしているか。</summary>
        public bool IsGroup => RoadEditing.IsGroup(_tool.Component.Network, Grip, _tool.Selection);

        /// <summary>つかんだ所から、動いた所まで。</summary>
        public Vec3 Offset => _to - Grip.Position;

        private RoadNetworkComponent Component => _tool.Component;

        private string UndoName
        {
            get
            {
                if (IsGroup)
                {
                    return "まとめて動かす";
                }

                return Grip.Kind switch
                {
                    GripKind.End => "端を動かす",
                    GripKind.Corner => "角を動かす",
                    GripKind.Line => "道路を曲げる",
                    GripKind.Curve => "半径を変える",
                    _ => "カーブを細かく直す",
                };
            }
        }

        /// <param name="mouse">押したときの、マウスの位置。</param>
        public void Begin(RoadGrip grip, Vector2 mouse)
        {
            Grip = grip;
            _to = grip.Position;
            _mouse = mouse;
            _position = HandleUtility.WorldToGUIPoint(
                Component.transform.TransformPoint(grip.Position.ToVector3()));
        }

        /// <summary>動かす先を決める。このあと <see cref="Refresh"/> を呼ぶまで、できあがりは変わらない。</summary>
        /// <param name="isFree">吸い付きと、数字の丸めを止めるか。</param>
        /// <param name="isSlow">ゆっくり動かすか。吸い付きと丸めも止める。</param>
        public void Move(Vector2 mouse, bool isFree, bool isSlow)
        {
            _position += (mouse - _mouse) * (isSlow ? SlowShare : 1);
            _mouse = mouse;
            _isFree = isFree || isSlow;
        }

        /// <summary>マウスを動かさずに、Shiftか Ctrlだけが変わったとき。</summary>
        public void Move(bool isFree, bool isSlow) => Move(_mouse, isFree, isSlow);

        /// <summary>できあがりを作り直して見せる。</summary>
        public void Refresh()
        {
            // 空を指したときは、最後の位置のままにする。
            SnapQuery aim = SceneAim.ReadAt(Component, _position, Grip.Position.Y);
            if (aim == null)
            {
                return;
            }

            aim.IsFree = _isFree;
            aim.Off = RoadDrawingSettings.instance.SnapsOff;
            bool canSnap = !IsGroup
                && (Grip.Kind == GripKind.End || Grip.Kind == GripKind.Corner || Grip.Kind == GripKind.Line);
            Snap = canSnap ? RoadSnapper.SnapDragged(Component.Index, aim, Grip) : null;
            _to = Snap?.Position ?? aim.Ground;
            if (Offset.Length <= SamePoint)
            {
                Preview = null;
                Component.EndPreview();
                return;
            }

            Preview = RoadEditing.Preview(Component.Network, Component.TypeSource, Edit);
            Component.ShowPreview(Preview.Network, Preview.ChangedRoadIds);
        }

        /// <summary>離す。見えているとおりに道路網を変え、動かしたものを選ぶ。</summary>
        public void Drop()
        {
            Component.EndPreview();
            RoadGrip grip = Grip;
            RoadNetwork network = Component.Network;
            int corners = network.FindRoad(grip.RoadId).Corners.Count;
            bool isGroup = IsGroup;
            if (Preview != null && _tool.Commit(UndoName, Edit) && !isGroup)
            {
                // 端はつながると、角はまっすぐに戻すと、なくなる。
                int expected = grip.Kind == GripKind.Line ? corners + 1 : corners;
                bool isLeft = grip.Kind == GripKind.End
                    ? network.FindNode(grip.Point.NodeId) != null
                    : network.FindRoad(grip.RoadId)?.Corners.Count == expected;
                _tool.Selection.Clear();
                if (isLeft)
                {
                    _tool.Selection.Select(network, grip.Kind == GripKind.Line
                        ? RoadPointId.Corner(grip.RoadId, grip.CornerIndex)
                        : grip.Point);
                }
            }

            Clear();
        }

        /// <summary>つかむ前に戻す。</summary>
        public void Cancel()
        {
            if (Component != null)
            {
                Component.EndPreview();
            }

            Clear();
        }

        private EditResult Edit(RoadNetworkEditor editor) =>
            RoadEditing.Drag(editor, Grip, _tool.Selection, _to, _isFree);

        private void Clear()
        {
            Grip = null;
            Preview = null;
            Snap = null;
        }
    }
}
