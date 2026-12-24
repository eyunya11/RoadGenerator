using System;
using System.Collections.Generic;
using System.Linq;
using RoadGenerator.Core;
using RoadGenerator.UnityRuntime;

namespace RoadGenerator.UnityEditorTools
{
    /// <summary>まとめて整える操作の、できあがりの見本。決めるまでは、仮の表示だけを変える。</summary>
    public sealed class RoadTidier
    {
        private readonly RoadDrawingTool _tool;
        private int[] _roadIds;
        private RoadPointId[] _points;
        private Func<RoadNetworkEditor, EditResult> _edit;

        internal RoadTidier(RoadDrawingTool tool) => _tool = tool;

        /// <summary>見本を見ている操作。見ていなければ null。</summary>
        public TidyKind? Kind { get; private set; }

        /// <summary>決めたときのできあがり。見本を見ていなければ null。</summary>
        public EditPreview Preview { get; private set; }

        /// <summary>今の、道路に沿った高さ。新しい道路を作る操作では null。</summary>
        public RoadProfile Before { get; private set; }

        /// <summary>決めたあとの、道路に沿った高さ。断られる操作では null。</summary>
        public RoadProfile After { get; private set; }

        /// <summary>コピーの、実際に使う間隔。いつも正の数。</summary>
        internal double CopyGap { get; private set; }

        private RoadNetworkComponent Component => _tool.Component;

        private RoadSelection Selection => _tool.Selection;

        /// <summary>その操作を始められない理由。始められれば空。</summary>
        public string WhyNot(TidyKind kind) => TryFindPath(kind, out _);

        /// <summary>見本を見せる。始められないときは何もしない。</summary>
        public void Begin(TidyKind kind)
        {
            if (WhyNot(kind) != "")
            {
                return;
            }

            Kind = kind;
            _roadIds = Selection.RoadIds.ToArray();
            _points = Selection.Points.ToArray();
            _tool.Refresh();
        }

        /// <summary>見本を作り直す。選んだものが変わっていれば、見本をやめる。</summary>
        public void Refresh()
        {
            StopIfReselected();
            if (Kind == null)
            {
                return;
            }

            if (TryFindPath(Kind.Value, out RoadPath path) != "")
            {
                Cancel();
                return;
            }

            _edit = EditFor(Kind.Value, path);
            Preview = RoadEditing.Preview(Component.Network, Component.TypeSource, _edit);
            Component.ShowPreview(Preview.Network, Preview.ChangedRoadIds);

            bool isNew = Kind == TidyKind.Connect || Kind == TidyKind.Copy;
            Before = isNew ? null : RoadProfile.Along(Component.Network, Component.TypeSource, path.Parts);
            After = Preview.Error != EditError.None
                ? null
                : RoadProfile.Along(
                    Preview.Network, Component.TypeSource,
                    isNew ? PartsOf(Preview) : path.Parts);
        }

        /// <summary>見本のとおりに道路網を変える。断られたら理由を画面に出し、見本を続ける。</summary>
        public void Decide()
        {
            // 見本のあとに、設定画面やスクリプトから道路が変わっていることがある。
            Refresh();
            if (Kind != null)
            {
                _tool.Commit(NameOf(Kind.Value), _edit);
                _tool.Refresh();
            }
        }

        /// <summary>見本をやめ、元の表示に戻す。</summary>
        public void Cancel()
        {
            if (Kind == null)
            {
                return;
            }

            Kind = null;
            Preview = null;
            Before = null;
            After = null;
            _edit = null;
            if (Component != null)
            {
                Component.EndPreview();
            }
        }

        internal void StopIfReselected()
        {
            if (Kind != null && !(Selection.RoadIds.Count == _roadIds.Length && _roadIds.All(Selection.RoadIds.Contains)
                && Selection.Points.Count == _points.Length && _points.All(Selection.Points.Contains)))
            {
                Cancel();
            }
        }

        internal static string NameOf(TidyKind kind) => kind switch
        {
            TidyKind.Slope => "坂を整える",
            TidyKind.Straighten => "まっすぐにする",
            TidyKind.Connect => "端をつなぐ",
            _ => "平行にコピー",
        };

        /// <returns>区間が使えない理由。使えれば空。</returns>
        /// <param name="path">端をつなぐときは null。</param>
        private string TryFindPath(TidyKind kind, out RoadPath path)
        {
            path = null;
            if (kind == TidyKind.Connect)
            {
                return Selection.RoadIds.Count == 0 && Selection.Points.Count == 2 && Selection.Points.All(point =>
                    point.IsNode && RoadTidying.CanConnect(Component.Network, point.NodeId))
                    ? ""
                    : "1本だけが使っている端を、2つ選んでください";
            }

            EditError error = RoadPath.TryFind(Component.Index, Selection, out path);
            if (error != EditError.None)
            {
                return DrawingText.Error(error);
            }

            return kind == TidyKind.Copy && !path.CoversWholeRoads ? "道路を、端から端まで選んでください" : "";
        }

        private Func<RoadNetworkEditor, EditResult> EditFor(TidyKind kind, RoadPath path)
        {
            RoadDrawingSettings settings = RoadDrawingSettings.instance;
            switch (kind)
            {
                case TidyKind.Slope:
                    return editor => RoadTidying.Slope(editor, path, settings.Slope);
                case TidyKind.Straighten:
                    return editor => RoadTidying.Straighten(editor, path);
                case TidyKind.Connect:
                    int first = _points[0].NodeId;
                    int second = _points[1].NodeId;
                    string typeId = TypeOfEnd(first) == TypeOfEnd(second)
                        ? TypeOfEnd(first)
                        : settings.TypeFor(Component)?.Id;
                    return editor => RoadTidying.Connect(editor, first, second, typeId);
                default:
                    CopyGap = path.Parts.Max(part => settings.CopyGapFor(
                        Component.TypeSource.Find(Component.Network.FindRoad(part.RoadId).TypeId),
                        Component.TypeSource.Find(settings.Copy.TypeId), part.IsReversed));
                    var plan = new CopyPlan
                    {
                        Gap = CopyGap * (settings.IsCopyOnLeft ? -1 : 1),
                        Height = settings.Copy.Height,
                        IsReversed = settings.Copy.IsReversed,
                        TypeId = settings.Copy.TypeId,
                    };
                    return editor => RoadTidying.CopyParallel(editor, path, plan);
            }
        }

        private string TypeOfEnd(int nodeId) =>
            Component.Network.Roads.First(road => road.StartNodeId == nodeId || road.EndNodeId == nodeId).TypeId;

        /// <summary>できた道路を、端から順に並べる。</summary>
        private IReadOnlyList<RoadPathPart> PartsOf(EditPreview preview)
        {
            var made = new RoadSelection();
            foreach (int id in preview.ChangedRoadIds)
            {
                made.ToggleRoad(preview.Network, id);
            }

            RoadPath.TryFind(new RoadIndex(preview.Network, Component.TypeSource), made, out RoadPath path);
            return path?.Parts ?? Array.Empty<RoadPathPart>();
        }
    }
}
