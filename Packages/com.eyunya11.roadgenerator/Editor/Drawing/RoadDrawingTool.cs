using System;
using System.Collections.Generic;
using System.Linq;
using RoadGenerator.Core;
using RoadGenerator.UnityRuntime;
using UnityEditor;
using UnityEditor.EditorTools;
using UnityEngine;

namespace RoadGenerator.UnityEditorTools
{
    /// <summary>編集画面でクリックを続けて、道路を引く道具。</summary>
    [EditorTool("道路を引く", typeof(RoadNetworkComponent))]
    public sealed class RoadDrawingTool : EditorTool
    {
        private const string UndoName = "道路を引く";

        /// <summary>これより動かさずに離したら、クリックとみなす（画素）。</summary>
        private const float ClickPixels = 5;

        private const double SamePoint = 0.01;
        private const double HeightStep = 1;
        private const double LargeHeightStep = 5;

        private static readonly int ControlHint = "RoadDrawingTool".GetHashCode();
        private static readonly string[] DeleteCommands = { "SoftDelete", "Delete", "Cut" };

        private RoadDraftObject _draft;

        // 引いている相手。選択を変えたあとは target が使えないので、覚えておく。
        private RoadNetworkComponent _component;
        private SnapQuery _aim;
        private SnapQuery _pressAim;
        private Vector2 _pressPosition;
        private Vector2 _rightPressPosition;
        private int _pressCount;
        private int _pressControl;

        /// <summary>今使っている道具。使っていなければ null。</summary>
        public static RoadDrawingTool Active { get; private set; }

        /// <summary>置いた点。道路網から見た位置。</summary>
        public IReadOnlyList<Vec3> Points =>
            _draft != null ? _draft.Draft.Points : (IReadOnlyList<Vec3>)Array.Empty<Vec3>();

        /// <summary>次の点を置く所。画面の外を指していれば null。</summary>
        public SnapResult Snap { get; private set; }

        /// <summary>次の点を置いたときの、できあがり。置いた点がなければ null。</summary>
        public DrawingPreview Preview { get; private set; }

        internal RoadNetworkComponent Component => _component;

        public override GUIContent toolbarIcon =>
            new GUIContent(EditorGUIUtility.IconContent("Grid.PaintTool").image, "道路を引く");

        public override bool IsAvailable() => target is RoadNetworkComponent component && component.CanEdit;

        public override void OnActivated()
        {
            Active = this;
            _component = target as RoadNetworkComponent;
            _draft = RoadDraftObject.Create();
            Undo.undoRedoPerformed += Refresh;
        }

        public override void OnWillBeDeactivated()
        {
            Undo.undoRedoPerformed -= Refresh;
            if (_pressControl != 0 && GUIUtility.hotControl == _pressControl)
            {
                GUIUtility.hotControl = 0;
            }

            Cancel();
            DestroyImmediate(_draft);
            _aim = null;
            if (Active == this)
            {
                Active = null;
            }
        }

        public override void OnToolGUI(EditorWindow window)
        {
            if (!(window is SceneView view) || _component == null || _draft == null || !_component.CanEdit)
            {
                return;
            }

            Event input = Event.current;
            int control = GUIUtility.GetControlID(ControlHint, FocusType.Passive);
            switch (input.GetTypeForControl(control))
            {
                case EventType.Layout:
                    HandleUtility.AddDefaultControl(control);
                    break;
                case EventType.Repaint:
                    DrawingGuides.Draw(this, _component, RoadDrawingSettings.instance.HeightOffset);
                    break;
                case EventType.KeyDown:
                case EventType.KeyUp:
                    OnKey(input);
                    break;
                case EventType.ValidateCommand:
                case EventType.ExecuteCommand:
                    OnCommand(view, input);
                    break;
                case EventType.MouseMove:
                case EventType.MouseDrag:
                case EventType.MouseDown:
                case EventType.MouseUp:
                    OnMouse(input, control);
                    break;
            }
        }

        /// <summary>設定か置いた点が変わったあとに、できあがりを作り直す。</summary>
        internal void Refresh()
        {
            Snap = null;
            Preview = null;
            if (_component == null || _draft == null)
            {
                return;
            }

            if (_aim != null)
            {
                Snap = SnapTo(_aim);
            }

            if (Snap != null && Points.Count > 0)
            {
                Preview = RoadDrawing.Preview(
                    _component.Network, _component.TypeSource, CurrentDraft(), Snap.Position);
                _component.ShowPreview(Preview.Network, Preview.ChangedRoadIds);
            }
            else
            {
                _component.EndPreview();
            }

            SceneView.RepaintAll();
        }

        private void OnMouse(Event input, int control)
        {
            // 右のドラッグなどで視点を動かしている間は、標準の操作に任せる。
            bool isBusy = GUIUtility.hotControl != 0 && GUIUtility.hotControl != control;

            // 押したあとにAltを押しても、離したことは必ず受け取る。
            bool isRelease = input.type == EventType.MouseUp && input.button == 0
                && GUIUtility.hotControl == control;
            if (!isRelease && (Tools.viewToolActive || input.alt || isBusy))
            {
                return;
            }

            _aim = SceneAim.Read(_component, input.mousePosition);
            if (_aim != null)
            {
                _aim.IsFree = input.shift;
            }

            switch (input.type)
            {
                case EventType.MouseDown when input.button == 0:
                    GUIUtility.hotControl = control;
                    _pressControl = control;
                    _pressAim = _aim;
                    _pressPosition = input.mousePosition;
                    _pressCount = input.clickCount;
                    input.Use();
                    break;
                case EventType.MouseUp when isRelease:
                    GUIUtility.hotControl = 0;
                    Release(input.mousePosition);
                    input.Use();
                    break;
                case EventType.MouseDown when input.button == 1:
                    // ここで使うと、ドラッグで視点を動かせなくなる。
                    _rightPressPosition = input.mousePosition;
                    break;
                case EventType.MouseUp when input.button == 1 && Points.Count > 0
                    && (input.mousePosition - _rightPressPosition).magnitude <= ClickPixels:
                    Finish();
                    input.Use();
                    break;
            }

            Refresh();
        }

        private void Release(Vector2 position)
        {
            if (Points.Count > 0 && (_pressCount > 1 || IsLastPoint(position)))
            {
                Finish();
                return;
            }

            bool isDrag = (position - _pressPosition).magnitude > ClickPixels;
            if (Points.Count == 0 && isDrag)
            {
                Place(_pressAim);
            }

            Place(_aim);
        }

        private bool IsLastPoint(Vector2 position)
        {
            Vec3 last = Points[Points.Count - 1];
            Vector3 world = _component.transform.TransformPoint(last.ToVector3());
            return (HandleUtility.WorldToGUIPoint(world) - position).magnitude <= ClickPixels
                || (_aim != null && (SnapTo(_aim).Position.Plan - last.Plan).Length <= SamePoint);
        }

        private void OnKey(Event input)
        {
            if (input.keyCode == KeyCode.LeftShift || input.keyCode == KeyCode.RightShift)
            {
                if (_aim != null)
                {
                    _aim.IsFree = input.type == EventType.KeyDown;
                    Refresh();
                }

                return;
            }

            if (input.type != EventType.KeyDown)
            {
                return;
            }

            switch (input.keyCode)
            {
                case KeyCode.PageUp:
                case KeyCode.PageDown:
                    double step = input.shift ? LargeHeightStep : HeightStep;
                    RoadDrawingSettings.instance.HeightOffset += input.keyCode == KeyCode.PageUp ? step : -step;
                    break;
                case KeyCode.Return when Points.Count > 0:
                case KeyCode.KeypadEnter when Points.Count > 0:
                    Finish();
                    break;
                case KeyCode.Escape when Points.Count > 0:
                    Cancel();
                    break;
                default:
                    return;
            }

            input.Use();
            Refresh();
        }

        // 受け取らないと、選択中の道路網のオブジェクトごと消える。
        private static void OnCommand(SceneView view, Event input)
        {
            if (!DeleteCommands.Contains(input.commandName))
            {
                return;
            }

            if (input.type == EventType.ExecuteCommand)
            {
                view.ShowNotification(new GUIContent("道路を引いている間は、道路網を消せません"));
            }

            input.Use();
        }

        private void Place(SnapQuery aim)
        {
            if (aim == null)
            {
                return;
            }

            SnapResult snap = SnapTo(aim);
            Undo.IncrementCurrentGroup();
            Undo.RecordObject(_draft, "点を置く");
            if (Points.Count == 0)
            {
                _draft.Draft.SetStartDirection(snap.RoadDirection);
            }

            _draft.Draft.Points.Add(snap.Position);
            Undo.FlushUndoRecordObjects();
        }

        private void Finish()
        {
            RoadDraft draft = CurrentDraft();
            if (draft.Points.Count < 2)
            {
                Cancel();
                return;
            }

            Undo.IncrementCurrentGroup();
            Undo.RecordObject(_component, UndoName);
            EditResult result = _component.Edit(editor => RoadDrawing.Commit(editor, draft));
            if (!result.Success)
            {
                // 置いた点は残し、設定を直してから引き終われるようにする。
                if (SceneView.lastActiveSceneView != null)
                {
                    SceneView.lastActiveSceneView.ShowNotification(new GUIContent(DrawingText.Error(result.Error)));
                }

                return;
            }

            PrefabUtility.RecordPrefabInstancePropertyModifications(_component);
            Undo.FlushUndoRecordObjects();
            Cancel();
            Undo.IncrementCurrentGroup();
        }

        /// <summary>置いた点と、そのCtrl+Zの記録だけを消す。途中でした別の操作の記録は残る。</summary>
        private void Cancel()
        {
            if (_component != null)
            {
                _component.EndPreview();
            }

            if (_draft != null)
            {
                Undo.ClearUndo(_draft);
                _draft.Draft = new RoadDraft();
            }

            Preview = null;
        }

        private SnapResult SnapTo(SnapQuery aim)
        {
            aim.Points = Points;
            aim.StartDirection = _draft.Draft.StartDirection;
            RoadDrawingSettings settings = RoadDrawingSettings.instance;
            aim.HeightOffset = settings.HeightOffset + RoadDrawing.GroundLift(settings.TypeFor(_component));
            aim.Off = settings.SnapsOff;
            return RoadSnapper.Snap(_component.Index, aim);
        }

        /// <summary>置いた点と、今の設定を合わせたもの。</summary>
        private RoadDraft CurrentDraft()
        {
            RoadDrawingSettings settings = RoadDrawingSettings.instance;
            RoadType type = settings.TypeFor(_component);
            var draft = new RoadDraft
            {
                TypeId = type?.Id,
                Points = Points.ToList(),
                IsParallel = settings.IsParallel,
                ParallelGap = settings.GapFor(type) * (settings.IsOnLeft ? -1 : 1),
            };
            draft.SetStartDirection(_draft.Draft.StartDirection);
            return draft;
        }
    }
}
