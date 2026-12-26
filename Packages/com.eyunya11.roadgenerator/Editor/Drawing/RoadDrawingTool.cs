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
    /// <summary>編集画面でクリックを続けて、道路を引く道具。引いた道路をつかんで直すこともできる。</summary>
    [EditorTool("道路を引く", typeof(RoadNetworkComponent))]
    public sealed class RoadDrawingTool : EditorTool
    {
        private const string UndoName = "道路を引く";

        /// <summary>これより動かさずに離したら、クリックとみなす（画素）。</summary>
        private const float ClickPixels = 5;

        private const double SamePoint = 0.01;
        private const double HeightStep = 1;
        private const double LargeHeightStep = 5;

        // 選んだものの高さを変える量。
        private const double LiftStep = 0.1;
        private const double LargeLiftStep = 1;
        private const double SmallLiftStep = 0.01;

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
        private RoadGrip _pressGrip;
        private bool _isShiftPress;
        private RangeHandle _pressHandle;
        private RoadCrosswalk _pressCrosswalk;
        private Vector2 _mouse;
        private RoadGrabber _roadGrabber;
        private RangeGrabber _rangeGrabber;
        private CrosswalkGrabber _crosswalkGrabber;

        // 3つのうち、最後に使ったほう。
        private IGrabber _grabber;
        private SelectionBox _box;

        /// <summary>今使っている道具。使っていなければ null。</summary>
        public static RoadDrawingTool Active { get; private set; }

        /// <summary>置いた点。道路網から見た位置。</summary>
        public IReadOnlyList<Vec3> Points =>
            _draft != null ? _draft.Draft.Points : (IReadOnlyList<Vec3>)Array.Empty<Vec3>();

        /// <summary>次の点を置く所。画面の外を指していれば null。</summary>
        public SnapResult Snap { get; private set; }

        /// <summary>次の点を置いたときの、できあがり。置いた点がなければ null。</summary>
        public DrawingPreview Preview { get; private set; }

        /// <summary>まとめて直すために選んだもの。</summary>
        public RoadSelection Selection { get; } = new RoadSelection();

        /// <summary>設備を変えるために選んだ交差点。道路や点とは、同時に選ばない。</summary>
        public JunctionSelection SelectedJunction { get; } = new JunctionSelection();

        /// <summary>マウスの下の、つかめる所。引いている途中と、道路の外では null。</summary>
        public RoadGrip Hover { get; private set; }

        /// <summary>マウスの下の、範囲の端。なければ null。</summary>
        internal RangeHandle HoverHandle { get; private set; }

        /// <summary>マウスの下の、途中の横断歩道の印。なければ null。</summary>
        internal RoadCrosswalk HoverCrosswalk { get; private set; }

        /// <summary>つかんで動かしているときの、できあがり。動かしていなければ null。</summary>
        public EditPreview DragPreview => _grabber?.Preview;

        /// <summary>選んだ道路をまとめて整える操作。道具を使い始める前は null。</summary>
        public RoadTidier Tidier { get; private set; }

        internal RoadNetworkComponent Component => _component;

        internal RoadGrabber Grabber => _roadGrabber;

        internal RangeGrabber RangeGrabber => _rangeGrabber;

        internal CrosswalkGrabber CrosswalkGrabber => _crosswalkGrabber;

        /// <summary>囲んで選んでいる四角。囲んでいなければ null。</summary>
        internal SelectionBox Box => _box;

        private bool IsGrabbing => _grabber?.IsGrabbing == true;

        private bool IsDragging => IsGrabbing || _box != null;

        public override GUIContent toolbarIcon =>
            new GUIContent(EditorGUIUtility.IconContent("Grid.PaintTool").image, "道路を引く");

        public override bool IsAvailable() => target is RoadNetworkComponent component && component.CanEdit;

        public override void OnActivated()
        {
            Active = this;
            _component = target as RoadNetworkComponent;
            _draft = RoadDraftObject.Create();
            _grabber = _roadGrabber = new RoadGrabber(this);
            _rangeGrabber = new RangeGrabber(this);
            _crosswalkGrabber = new CrosswalkGrabber(this);
            Tidier = new RoadTidier(this);
            Selection.Clear();
            SelectedJunction.Clear();
            Undo.undoRedoPerformed += OnUndo;
        }

        public override void OnWillBeDeactivated()
        {
            Undo.undoRedoPerformed -= OnUndo;
            StopDragging();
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
            if (!(window is SceneView) || _component == null || _draft == null || !_component.CanEdit)
            {
                StopDragging();
                return;
            }

            if (IsDragging && GUIUtility.hotControl != _pressControl)
            {
                StopDragging();
            }

            // 設定画面やスクリプトから、道路が変わっていることがある。
            PruneSelection();
            Tidier.StopIfReselected();

            Event input = Event.current;
            int control = GUIUtility.GetControlID(ControlHint, FocusType.Passive);
            switch (input.GetTypeForControl(control))
            {
                case EventType.Layout:
                    HandleUtility.AddDefaultControl(control);
                    break;
                case EventType.Repaint:
                    if (Points.Count == 0)
                    {
                        EditingGuides.Draw(this, _component);
                    }

                    DrawingGuides.Draw(this, _component, RoadDrawingSettings.instance.HeightOffset);
                    break;
                case EventType.KeyDown:
                case EventType.KeyUp:
                    OnKey(input);
                    break;
                case EventType.ValidateCommand:
                case EventType.ExecuteCommand:
                    OnCommand(input);
                    break;
                case EventType.MouseMove:
                case EventType.MouseDrag:
                case EventType.MouseDown:
                case EventType.MouseUp:
                    OnMouse(input, control);
                    break;
            }
        }

        /// <summary>この点か交わりのある交差点だけを選ぶ。</summary>
        internal void SelectJunction(int placeId)
        {
            Tidier.Cancel();
            Selection.Clear();
            SelectedJunction.Select(placeId);
            Refresh();
        }

        /// <summary>なくなったものを外す。道路や点を選ぶか、道路を引き始めたら、交差点も外す。</summary>
        internal void PruneSelection()
        {
            Selection.Prune(_component.Network);
            if (!SelectedJunction.IsEmpty
                && (!Selection.IsEmpty || Points.Count > 0 || SelectedJunction.Find(_component.Index) == null))
            {
                SelectedJunction.Clear();
            }
        }

        /// <summary>設定か置いた点が変わったあとに、できあがりを作り直す。</summary>
        internal void Refresh()
        {
            Snap = null;
            Preview = null;
            Hover = null;
            HoverHandle = null;
            HoverCrosswalk = null;
            if (_component == null || _draft == null)
            {
                return;
            }

            if (IsGrabbing)
            {
                _grabber.Refresh();
                SceneView.RepaintAll();
                return;
            }

            Tidier.Refresh();
            if (Tidier.Kind != null)
            {
                SceneView.RepaintAll();
                return;
            }

            if (Points.Count == 0 && _box == null)
            {
                HoverHandle = FindHandle(_mouse);
                HoverCrosswalk = HoverHandle == null ? FindCrosswalk(_mouse) : null;
            }

            // 範囲の端と横断歩道の印の上では、道路をつかんだり引いたりしない。
            if (_aim != null && _box == null && HoverHandle == null && HoverCrosswalk == null)
            {
                Snap = SnapTo(_aim);
                Hover = Points.Count == 0 ? RoadGripFinder.Find(_component.Index, _aim, Selection) : null;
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

        /// <summary>Ctrl+Zで戻せる形で、道路網を編集する。断られたら何も変えず、理由を画面に出す。</summary>
        /// <param name="edit">先に写しで試すので、2回呼ばれる。</param>
        /// <param name="notFound">直せるものがなかったときに出す文。</param>
        /// <returns>断られなければ true。</returns>
        internal bool Commit(string undoName, Func<RoadNetworkEditor, EditResult> edit, string notFound = null)
        {
            EditPreview preview = RoadEditing.Preview(_component.Network, _component.TypeSource, edit);
            if (preview.Error != EditError.None)
            {
                Notify(preview.Error == EditError.NotFound && notFound != null
                    ? notFound
                    : DrawingText.Error(preview.Error));
                return false;
            }

            if (preview.ChangedRoadIds.Count == 0
                && RoadNetworkDiff.HasSameJunctionEdits(_component.Network, preview.Network))
            {
                return true;
            }

            Undo.IncrementCurrentGroup();
            Undo.RecordObject(_component, undoName);
            if (RoadNetworkMenu.LacksObjects(_component, preview.Network))
            {
                RoadNetworkMenu.FillObjects(_component);
            }

            _component.Edit(edit);
            Tidier.Cancel();
            PrefabUtility.RecordPrefabInstancePropertyModifications(_component);
            Undo.FlushUndoRecordObjects();
            Undo.IncrementCurrentGroup();
            Selection.Prune(_component.Network);
            return true;
        }

        private static void Notify(string text)
        {
            if (SceneView.lastActiveSceneView != null)
            {
                SceneView.lastActiveSceneView.ShowNotification(new GUIContent(text));
            }
        }

        private void OnUndo()
        {
            StopDragging();
            if (_component != null)
            {
                Selection.Prune(_component.Network);
            }

            Refresh();
        }

        /// <summary>押しているマウスを放し、つかんでいるものを元に戻す。囲んでいる途中なら、選ばずにやめる。</summary>
        private void StopDragging()
        {
            if (_pressControl != 0 && GUIUtility.hotControl == _pressControl)
            {
                GUIUtility.hotControl = 0;
            }

            _pressControl = 0;
            _pressGrip = null;
            _pressHandle = null;
            _pressCrosswalk = null;
            _box = null;

            // スクリプトの読み込み直しのあとは、道具が始まる前に呼ばれることがある。
            _grabber?.Cancel();
            Tidier?.Cancel();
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

            _mouse = input.mousePosition;
            _aim = SceneAim.Read(_component, input.mousePosition);
            if (_aim != null)
            {
                _aim.IsFree = input.shift;
            }

            switch (input.type)
            {
                case EventType.MouseDown when input.button == 0:
                    Tidier.Cancel();
                    GUIUtility.hotControl = control;
                    _pressControl = control;
                    _pressAim = _aim;
                    _pressPosition = input.mousePosition;
                    _pressCount = input.clickCount;
                    _pressGrip = _aim != null && Points.Count == 0
                        ? RoadGripFinder.Find(_component.Index, _aim, Selection)
                        : null;
                    _isShiftPress = input.shift;
                    bool canPress = Points.Count == 0 && !input.shift;
                    _pressHandle = canPress ? FindHandle(input.mousePosition) : null;
                    _pressCrosswalk = canPress && _pressHandle == null ? FindCrosswalk(input.mousePosition) : null;
                    input.Use();
                    break;
                case EventType.MouseDrag when GUIUtility.hotControl == control && Points.Count == 0:
                    Pull(input);
                    input.Use();
                    break;
                case EventType.MouseUp when isRelease:
                    GUIUtility.hotControl = 0;
                    if (IsGrabbing)
                    {
                        _grabber.Move(input.mousePosition, input.shift, input.control);
                        _grabber.Refresh();
                        _grabber.Drop();
                    }
                    else if (_box != null)
                    {
                        _box.End = input.mousePosition;
                        Selection.AddInside(_component.Network, point => _box.Contains(_component, point));
                        _box = null;
                    }
                    else
                    {
                        Release(input.mousePosition);
                    }

                    _pressGrip = null;
                    input.Use();
                    break;
                case EventType.MouseDown when input.button == 1:
                    // ここで使うと、ドラッグで視点を動かせなくなる。
                    _rightPressPosition = input.mousePosition;
                    break;
                case EventType.MouseUp when input.button == 1 && !IsDragging
                    && (input.mousePosition - _rightPressPosition).magnitude <= ClickPixels:
                    Tidier.Cancel();
                    RightClick(input);
                    break;
            }

            // 見本は、マウスを動かしても変わらない。
            if (Tidier.Kind == null)
            {
                Refresh();
            }
        }

        /// <summary>何も引いていないときに、押したまま動かした。</summary>
        private void Pull(Event input)
        {
            if (!IsDragging && (input.mousePosition - _pressPosition).magnitude > ClickPixels)
            {
                if (_isShiftPress)
                {
                    _box = new SelectionBox(_pressPosition);
                }
                else if (_pressHandle != null)
                {
                    _grabber = _rangeGrabber;
                    _rangeGrabber.Begin(_pressHandle, _pressPosition);
                }
                else if (_pressCrosswalk != null)
                {
                    _grabber = _crosswalkGrabber;
                    _crosswalkGrabber.Begin(_pressCrosswalk, _pressPosition);
                }
                else if (_pressGrip != null)
                {
                    _grabber = _roadGrabber;
                    _roadGrabber.Begin(_pressGrip, _pressPosition);
                }
            }

            if (_box != null)
            {
                _box.End = input.mousePosition;
            }
            else if (IsGrabbing)
            {
                _grabber.Move(input.mousePosition, input.shift, input.control);
            }
        }

        /// <summary>マウスが指している、選んだ範囲の端。なければ null。</summary>
        private RangeHandle FindHandle(Vector2 mouse) => RangeEditing.HandlesOf(_component.Index, Selection)
            .Where(handle => SceneAim.IsOn(_component, handle.Position, mouse))
            .OrderBy(handle => SceneAim.PixelsTo(_component, handle.Position, mouse)).FirstOrDefault();

        /// <summary>マウスが指している、選んだ道路の横断歩道の印。なければ null。</summary>
        private RoadCrosswalk FindCrosswalk(Vector2 mouse) =>
            CrosswalkGrabber.CrosswalksOf(_component.Network, Selection)
                .Select(crosswalk => (Crosswalk: crosswalk, At: CrosswalkGrabber.PositionOf(_component.Index, crosswalk)))
                .Where(item => item.At != null && SceneAim.IsOn(_component, item.At.Value, mouse))
                .OrderBy(item => SceneAim.PixelsTo(_component, item.At.Value, mouse))
                .Select(item => item.Crosswalk).FirstOrDefault();

        /// <summary>道路をクリックして選ぶ。</summary>
        /// <returns>選ぶ操作でなければ false。</returns>
        private bool TryClickToSelect()
        {
            if (_pressHandle != null || _pressCrosswalk != null)
            {
                return true;
            }

            if (_pressGrip == null)
            {
                return false;
            }

            RoadNetwork network = _component.Network;
            bool isOnPoint = SceneAim.IsOn(_component, _pressGrip.Position, _pressPosition);
            bool isPoint = _pressGrip.Kind == GripKind.End || _pressGrip.Kind == GripKind.Corner;
            if (_pressGrip.Kind >= GripKind.FreeStart)
            {
                // 制御点の印の上では、何も始めない。
                return true;
            }

            if (!_isShiftPress)
            {
                if (_pressGrip.Kind != GripKind.Corner || !isOnPoint)
                {
                    return false;
                }

                Selection.Select(network, _pressGrip.Point);
                return true;
            }

            // 端のすぐ横から、吸い付かずに引き始められるように、道路の外では選ばない。
            // 角の印は、カーブの外側に離れていることがある。
            if (!(_pressGrip.Kind == GripKind.Corner && isOnPoint) && !_component.Index.TryPick(_pressAim.Ray, out _))
            {
                return false;
            }

            if (isPoint && isOnPoint)
            {
                Selection.Toggle(network, _pressGrip.Point);
            }
            else
            {
                Selection.ToggleRoad(network, _pressGrip.RoadId);
            }

            return true;
        }

        private void RightClick(Event input)
        {
            if (Points.Count > 0)
            {
                Finish();
                input.Use();
                return;
            }

            RoadGrip grip = _aim == null ? null : RoadGripFinder.Find(_component.Index, _aim, Selection);
            if (grip != null)
            {
                input.Use();
                Vec3 place = _component.Index.TryPick(_aim.Ray, out RoadHit hit)
                    ? _aim.Ray.PointAt(hit.RayDistance) : grip.Position;
                RoadMenu.Show(this, grip, place);
            }
        }

        private void Release(Vector2 position)
        {
            if (Points.Count == 0 && TryClickToSelect())
            {
                return;
            }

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
            if (IsDragging)
            {
                OnKeyWhileDragging(input);
                return;
            }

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
                case KeyCode.PageUp when Points.Count == 0 && !Selection.IsEmpty:
                case KeyCode.PageDown when Points.Count == 0 && !Selection.IsEmpty:
                    double lift = input.control ? SmallLiftStep : input.shift ? LargeLiftStep : LiftStep;
                    Lift(input.keyCode == KeyCode.PageUp ? lift : -lift);
                    break;
                case KeyCode.PageUp:
                case KeyCode.PageDown:
                    double step = input.shift ? LargeHeightStep : HeightStep;
                    RoadDrawingSettings.instance.HeightOffset += input.keyCode == KeyCode.PageUp ? step : -step;
                    break;
                case KeyCode.Return when Tidier.Kind != null:
                case KeyCode.KeypadEnter when Tidier.Kind != null:
                    Tidier.Decide();
                    break;
                case KeyCode.Escape when Tidier.Kind != null:
                    Tidier.Cancel();
                    break;
                case KeyCode.Return when Points.Count > 0:
                case KeyCode.KeypadEnter when Points.Count > 0:
                    Finish();
                    break;
                case KeyCode.Escape when Points.Count > 0:
                    Cancel();
                    break;
                case KeyCode.Escape when !SelectedJunction.IsEmpty:
                    SelectedJunction.Clear();
                    break;
                case KeyCode.Escape when !Selection.IsEmpty:
                    Selection.Clear();
                    break;
                default:
                    return;
            }

            input.Use();
            Refresh();
        }

        private void OnKeyWhileDragging(Event input)
        {
            bool isDown = input.type == EventType.KeyDown;
            switch (input.keyCode)
            {
                case KeyCode.LeftShift when IsGrabbing:
                case KeyCode.RightShift when IsGrabbing:
                    _grabber.Move(isDown, input.control);
                    Refresh();
                    break;
                case KeyCode.LeftControl when IsGrabbing:
                case KeyCode.RightControl when IsGrabbing:
                    _grabber.Move(input.shift, isDown);
                    Refresh();
                    break;
                case KeyCode.Escape when isDown:
                    StopDragging();
                    input.Use();
                    Refresh();
                    break;
                case KeyCode.PageUp:
                case KeyCode.PageDown:
                    input.Use();
                    break;
            }
        }

        // 受け取らないと、選択中の道路網のオブジェクトごと消える。
        private void OnCommand(Event input)
        {
            if (!DeleteCommands.Contains(input.commandName))
            {
                return;
            }

            if (input.type == EventType.ExecuteCommand)
            {
                if (Points.Count > 0 || IsDragging)
                {
                    Notify("道路を引いている間は、道路網を消せません");
                }
                else if (input.commandName == "Cut")
                {
                    Notify("道路の切り取りはできません。消すときはDeleteを押してください");
                }
                else
                {
                    Delete();
                }

                Refresh();
            }

            input.Use();
        }

        private void Delete()
        {
            if (Selection.IsEmpty)
            {
                Notify("消す道路や角を選んでください");
                return;
            }

            int range = Selection.RangeIndex;
            if (range >= 0)
            {
                int road = Selection.RoadIds.First();
                Commit("場所ごとの変更を消す", editor => editor.RemoveRange(road, range));
                return;
            }

            Commit(
                "道路を消す", editor => RoadEditing.Delete(editor, Selection),
                "端だけは消せません。道路を選んでください");
        }

        private void Lift(double height) => Commit(
            "高さを変える", editor => RoadEditing.Lift(editor, Selection, height),
            "道路の途中に付いた端の高さは変えられません。先に切り離してください");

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
                Selection.Clear();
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

            // 断られたら、置いた点は残し、設定を直してから引き終われるようにする。
            if (Commit(UndoName, editor => RoadDrawing.Commit(editor, draft)))
            {
                Cancel();
            }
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
