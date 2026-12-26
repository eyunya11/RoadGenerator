using System;
using System.Collections.Generic;
using System.Linq;
using RoadGenerator.Core;
using UnityEngine;

namespace RoadGenerator.UnityRuntime
{
    /// <summary>シーンに置く道路網。データだけを保存し、立体は有効になるたびに作り直す。</summary>
    [ExecuteAlways]
    [SelectionBase]
    [DisallowMultipleComponent]
    [AddComponentMenu("Road Generator/道路網")]
    public sealed class RoadNetworkComponent : MonoBehaviour
    {
        /// <summary>設定画面で入れられる、区切る長さの下限（m）。短すぎると、部品が増えて動かなくなる。</summary>
        private const double ShortestChunk = 10;

        private static readonly RoadTypeLibrary StandardTypes = new RoadTypeLibrary(StandardRoadTypes.All);

        // 種類や材質などのアセットが変わったときに、作り直す相手。
        private static readonly List<RoadNetworkComponent> Active = new List<RoadNetworkComponent>();

        [SerializeField] private RoadNetwork _network = new RoadNetwork();
        [SerializeField] private RoadTypeCatalog _types;
        [SerializeField] private RoadMaterialSet _materials;
        [SerializeField] private RoadObjectSet _objects;
        [SerializeField] private StopSignStyle _stopSigns;
        [SerializeField] private SignalAge _signalAges;
        [SerializeField] private MeshQuality _quality = new MeshQuality();

        [SerializeField] private bool _hasColliders = true;

        // すべてを作り直すか。変わった道路だけでよければ、_isChanged のほうを使う。
        [NonSerialized] private bool _isDirty;
        [NonSerialized] private bool _isChanged;

        // 最後に表示したときの中身。変わった道路を見つけるために比べる。
        [NonSerialized] private RoadNetwork _shownNetwork = new RoadNetwork();
        [NonSerialized] private object _shownSettings;
        [NonSerialized] private int _shownLayer;
        [NonSerialized] private RoadIndex _index;

        // 道路が変わったら、次に使うときに伝える。固定した色と、押しボタンの動きの途中を残すため、作り直さない。
        [NonSerialized] private RoadSignals _signals;
        [NonSerialized] private bool _hasOldSignals;

        // 灯器のある表示。null なら、次に使うときに探す。
        [NonSerialized] private GeneratedView[] _signalViews;
        [NonSerialized] private IReadOnlyList<NetworkProblem> _problems;
        [NonSerialized] private string _reported = "";

        public RoadNetwork Network
        {
            get => _network;
            set
            {
                _network = value ?? throw new ArgumentNullException(nameof(value));
                RebuildAll();
            }
        }

        /// <summary>道路の種類。null なら、最初から用意してある種類を使う。</summary>
        public RoadTypeCatalog Types
        {
            get => _types;
            set
            {
                _types = value;
                RebuildAll();
            }
        }

        public RoadMaterialSet Materials
        {
            get => _materials;
            set
            {
                _materials = value;
                RebuildAll();
            }
        }

        /// <summary>街路樹や街灯のモデル。null なら置かない。</summary>
        public RoadObjectSet Objects
        {
            get => _objects;
            set
            {
                _objects = value;
                RebuildAll();
            }
        }

        /// <summary>「止まれ」の標識の種類。</summary>
        public StopSignStyle StopSigns
        {
            get => _stopSigns;
            set
            {
                _stopSigns = value;
                RebuildAll();
            }
        }

        /// <summary>信号の灯器の新旧。新旧を決めた交差点では、そちらを使う。</summary>
        public SignalAge SignalAges
        {
            get => _signalAges;
            set
            {
                _signalAges = value;
                RebuildAll();
            }
        }

        /// <summary>形の細かさ。中の項目を直接変えたら、<see cref="RebuildAll"/> を呼ぶ。</summary>
        public MeshQuality Quality
        {
            get => _quality;
            set
            {
                _quality = value ?? throw new ArgumentNullException(nameof(value));
                RebuildAll();
            }
        }

        /// <summary>当たり判定を付けるか。切ると、<see cref="Road.HasCollider"/> に関係なく全部なくす。</summary>
        public bool HasColliders
        {
            get => _hasColliders;
            set
            {
                _hasColliders = value;
                RebuildAll();
            }
        }

        /// <summary>編集できるか。新しい版で保存されたデータは、壊さないように編集させない。</summary>
        public bool CanEdit => _network.Version <= RoadNetwork.CurrentVersion;

        /// <summary>データの問題。作り直すたびに調べ直す。</summary>
        public IReadOnlyList<NetworkProblem> Problems =>
            _problems ??= RoadNetworkValidator.Validate(_network, TypeSource);

        /// <summary>道路の形と、指した道路を調べる。編集のたびに取り直す。</summary>
        public RoadIndex Index => _index ??= new RoadIndex(_network, TypeSource);

        /// <summary>
        /// 信号。色を読み、時刻を渡し、固定できる。再生中は、時刻を渡さなければひとりでに進む。編集のたびに取り直す。
        /// </summary>
        public RoadSignals Signals
        {
            get
            {
                if (_signals == null)
                {
                    _signals = new RoadSignals(Index);
                }
                else if (_hasOldSignals)
                {
                    _signals.Refresh(Index);
                }

                _hasOldSignals = false;
                return _signals;
            }
        }

        /// <summary>この道路網で使う種類。<see cref="Types"/> が null なら、最初から用意してある種類。</summary>
        public IRoadTypeSource TypeSource => _types != null ? _types : (IRoadTypeSource)StandardTypes;

        // 部品を作ることは、種類、材質、モデルのアセットのほかは、この値だけで決まる。
        // 空の欄は、元に戻したあとに null とは別の値になるので、番号で比べる。
        private object Settings =>
            (IdOf(_types), IdOf(_materials), IdOf(_objects), _stopSigns, _signalAges, JsonUtility.ToJson(_quality),
                _hasColliders, gameObject.layer, _network.Version);

        /// <summary>Unityが、元に戻す操作かやり直しの途中か。</summary>
        private static bool IsUndoing
        {
            get
            {
#if UNITY_EDITOR
                return UnityEditor.Undo.isProcessing;
#else
                return false;
#endif
            }
        }

        /// <summary>道路か交差点の当たり判定か。</summary>
        public static bool IsRoad(Collider collider) => collider.GetComponentInParent<GeneratedView>() != null;

        /// <summary>道路を引く。Ctrl+Zと保存については、<see cref="Edit"/> を参照。</summary>
        /// <param name="points">道路網から見た位置（ローカル座標）。途中の点は角になる。</param>
        /// <exception cref="InvalidOperationException"><see cref="CanEdit"/> が false。</exception>
        public EditResult AddRoad(string typeId, IReadOnlyList<Vector3> points)
        {
            Vec3[] converted = points.Select(point => point.ToVec3()).ToArray();
            return Edit(editor => editor.AddRoad(typeId, converted));
        }

        /// <summary>
        /// 道路網を編集し、変わった道路だけを作り直す。断られた操作は何も変えない。
        /// エディタから使うときは、先に <c>Undo.RecordObject</c> を呼ぶ。呼ばないと、Ctrl+Zで戻せず、
        /// シーンに未保存の印も付かない。
        /// </summary>
        /// <param name="edit">いくつ操作してもよい。返した結果が、そのまま戻り値になる。</param>
        /// <exception cref="InvalidOperationException"><see cref="CanEdit"/> が false。</exception>
        public EditResult Edit(Func<RoadNetworkEditor, EditResult> edit)
        {
            if (!CanEdit)
            {
                throw new InvalidOperationException("新しい版で保存された道路網は編集できません。");
            }

            var editor = new RoadNetworkEditor(_network, TypeSource);
            try
            {
                return edit(editor);
            }
            finally
            {
                Rebuild(editor.ChangedRoadIds);
            }
        }

        /// <summary>
        /// 指定した道路と、最後の表示から変わった道路を作り直す。関わる交差点と、口の位置が変わった相手の道路も作り直す。
        /// なくなった道路は表示を消す。無効なときは何もしない。
        /// </summary>
        public void Rebuild(IEnumerable<int> roadIds)
        {
            _problems = null;
            _hasOldSignals = true;
            var ids = new HashSet<int>(roadIds);
            if (!isActiveAndEnabled || !CanEdit)
            {
                _index = null;
                return;
            }

            EndPreview();
            ids.UnionWith(RoadNetworkDiff.ChangedRoadIds(_shownNetwork, _network));
            _shownNetwork = _network.Clone();
            _index?.Refresh(ids);
            Junction[] junctions = FindChanges(Index, ids, out HashSet<GeneratedView> old);
            RemoveViews(old.Contains);
            Show(Index, ids, junctions, false);
        }

        /// <summary>
        /// 編集を決める前のできあがりを、仮に表示する。保存するデータは変えない。続けて呼ぶと、前の仮の表示と入れ替わる。
        /// ほかの理由で道路を作り直すと、仮の表示は終わる。
        /// </summary>
        /// <param name="edited"><see cref="Network"/> の写しを編集したもの。</param>
        /// <param name="changedRoadIds"><paramref name="edited"/> で、変わった道路と消えた道路。</param>
        public void ShowPreview(RoadNetwork edited, IReadOnlyCollection<int> changedRoadIds)
        {
            if (!isActiveAndEnabled || !CanEdit)
            {
                return;
            }

            // あとの Update で作り直すと、仮の表示が消えてしまう。
            ApplyChanges();
            RemoveViews(view => view.IsPreview);
            var index = new RoadIndex(edited, TypeSource);
            var ids = new HashSet<int>(changedRoadIds);
            Junction[] junctions = FindChanges(index, ids, out HashSet<GeneratedView> old);
            foreach (GeneratedView view in Views())
            {
                view.gameObject.SetActive(!old.Contains(view));
            }

            Show(index, ids, junctions, true);
        }

        /// <summary>仮の表示を消し、元の表示に戻す。</summary>
        public void EndPreview()
        {
            RemoveViews(view => view.IsPreview);
            foreach (GeneratedView view in Views())
            {
                view.gameObject.SetActive(true);
            }
        }

        /// <summary>すべての道路を作り直す。無効なときは何もしない。</summary>
        public void RebuildAll()
        {
            _isDirty = false;
            _isChanged = false;
            _problems = null;
            _index = null;
            _hasOldSignals = true;
            _shownSettings = Settings;
            _shownLayer = gameObject.layer;
            _shownNetwork = _network.Clone();
            if (!isActiveAndEnabled)
            {
                return;
            }

            RemoveViews(view => true);
            if (!CanEdit)
            {
                return;
            }

            int[] ids = _network.Roads.Select(road => road.Id).Distinct().ToArray();
            Show(Index, ids, JunctionFinder.Find(Index, ids), false);
        }

        /// <summary>次の Update で、すべての道路を作り直す。部品を作れない OnValidate の中からも呼べる。</summary>
        public void MarkDirty()
        {
            _isDirty = true;
            MarkChanged();
        }

        /// <summary>次の Update で、最後の表示から変わったものだけを作り直す。</summary>
        private void MarkChanged()
        {
            _isChanged = true;
            _problems = null;
            _index = null;
            _hasOldSignals = true;
#if UNITY_EDITOR
            UnityEditor.EditorApplication.QueuePlayerLoopUpdate();
#endif
        }

        /// <summary>種類、材質、モデルのアセットが変わったときに呼ぶ。</summary>
        internal static void MarkAllDirty()
        {
            foreach (RoadNetworkComponent component in Active)
            {
                component.MarkDirty();
            }
        }

        private void OnEnable()
        {
            Active.Add(this);
            if (IsUndoing && _shownSettings != null)
            {
                MarkChanged();
            }
            else
            {
                RebuildAll();
            }

            string text = string.Join("\n", Problems.Select(ProblemText.For));
            if (text != "" && text != _reported)
            {
                Debug.LogWarning($"道路網「{name}」に問題があります。\n{text}", this);
            }

            _reported = text;
        }

        private void OnDisable()
        {
            Active.Remove(this);
            if (!IsUndoing)
            {
                RemoveViews(view => true);
                return;
            }

#if UNITY_EDITOR
            // 元に戻すたびに、Unityはこの部品をいったん無効にして、すぐ有効に戻す。
            // 全部を作り直さないように、無効のまま終わったときだけ表示を消す。
            Transform parent = transform;
            UnityEditor.Undo.undoRedoPerformed += RemoveIfDisabled;

            void RemoveIfDisabled()
            {
                UnityEditor.Undo.undoRedoPerformed -= RemoveIfDisabled;
                if (parent != null && (this == null || !isActiveAndEnabled))
                {
                    RemoveViews(parent, view => true);
                }
            }
#endif
        }

        private void OnValidate()
        {
            _quality.ChunkLength = Math.Max(ShortestChunk, _quality.ChunkLength);
            MarkChanged();
        }

        private void Reset() => MarkDirty();

        private void Update()
        {
            if (_isChanged || _shownLayer != gameObject.layer)
            {
                ApplyChanges();
            }

            if (Application.isPlaying && CanEdit)
            {
                Signals.Advance(Time.deltaTime);
                ShowSignals();
            }
        }

        /// <summary>再生中の灯器を、今の色にする。仮の表示は、番の1つ目の色のままにする。</summary>
        private void ShowSignals()
        {
            _signalViews ??= Views().Where(view => view.HasSignals && !view.IsPreview).ToArray();
            foreach (GeneratedView view in _signalViews)
            {
                view.ShowSignals(Signals);
            }
        }

        private void ApplyChanges()
        {
            if (_isDirty || !Settings.Equals(_shownSettings))
            {
                RebuildAll();
            }
            else if (_isChanged)
            {
                _isChanged = false;

                // プレハブを元に戻したときなど、表示だけが消えていることがある。
                var shown = new HashSet<int>(Views().OfType<RoadView>().Select(view => view.RoadId));
                Rebuild(_network.Roads.Select(road => road.Id).Where(id => !shown.Contains(id)).ToArray());
            }
        }

        private static int IdOf(UnityEngine.Object asset) => asset != null ? asset.GetInstanceID() : 0;

        /// <summary>今の表示と比べて、作り直すものを見つける。</summary>
        /// <param name="index">これから表示する道路網。</param>
        /// <param name="ids">変わった道路。口の位置が変わった相手の道路を足す。</param>
        /// <param name="old">もう使えない、今の表示。</param>
        /// <returns>作る交差点。</returns>
        private Junction[] FindChanges(RoadIndex index, HashSet<int> ids, out HashSet<GeneratedView> old)
        {
            GeneratedView[] views = Views();
            JunctionView[] shown = views.OfType<JunctionView>().ToArray();

            // 交差点がまとまったり分かれたりすると、変わった道路が通らない交差点も変わる。
            var around = new HashSet<int>(ids);
            around.UnionWith(shown.Where(view => view.Junction.RoadIds.Any(ids.Contains))
                .SelectMany(view => view.Junction.RoadIds));
            around.UnionWith(JunctionFinder.Find(index, ids).SelectMany(junction => junction.RoadIds));
            Junction[] junctions = JunctionFinder.Find(index, around).ToArray();

            Junction[] kept = junctions.Where(junction => !junction.RoadIds.Any(ids.Contains)
                && shown.Any(view => view.Junction.HasSameShape(junction))).ToArray();
            old = new HashSet<GeneratedView>(shown.Where(view => view.Junction.RoadIds.Any(around.Contains)
                && !kept.Any(junction => view.Junction.HasSameShape(junction))));

            foreach (RoadView view in views.OfType<RoadView>().Where(view => around.Contains(view.RoadId)))
            {
                if (ids.Contains(view.RoadId) || !view.Extras.Equals(index.ExtrasOf(view.RoadId)))
                {
                    ids.Add(view.RoadId);
                    old.Add(view);
                }
            }

            return junctions.Except(kept).ToArray();
        }

        private void Show(
            RoadIndex index, IEnumerable<int> roadIds, IEnumerable<Junction> junctions, bool isPreview)
        {
            foreach (int id in roadIds)
            {
                // 同じ番号の道路があれば、先のものだけを使う。
                Road road = index.Network.FindRoad(id);
                RoadShape shape = index.Shape(id);
                if (shape != null)
                {
                    bool isMissing = IsMissing(road);
                    RoadView.Create(
                        transform, road, shape, TypeSource.Find(road.TypeId), index.ExtrasOf(id), _quality,
                        _signalAges, MaterialFor(isMissing), isMissing ? null : _objects,
                        !isPreview && _hasColliders && road.HasCollider, isPreview);
                }
            }

            foreach (Junction junction in junctions)
            {
                Road[] roads = junction.RoadIds.Select(index.Network.FindRoad).ToArray();
                bool isMissing = roads.All(IsMissing);
                JunctionView.Create(
                    transform, index, junction, _quality, _stopSigns, _signalAges, MaterialFor(isMissing),
                    isMissing ? null : _objects,
                    !isPreview && _hasColliders && roads.Any(road => road.HasCollider), isPreview);
            }

            // 次の Update まで待つと、作り直した灯器だけ、1コマ違う色になる。
            _signalViews = null;
            if (Application.isPlaying && !isPreview)
            {
                ShowSignals();
            }
        }

        private bool IsMissing(Road road)
        {
            RoadType type = TypeSource.Find(road.TypeId);
            return type == null || !type.IsValid;
        }

        private Func<SurfaceKind, Material> MaterialFor(bool isMissing) =>
            surface => _materials == null ? null : isMissing ? _materials.Missing : _materials.For(surface);

        // 道路網を複製すると表示も写るので、覚えているものだけでなく、子をすべて調べて消す。
        private void RemoveViews(Predicate<GeneratedView> isTarget)
        {
            _signalViews = null;
            RemoveViews(transform, isTarget);
        }

        private static void RemoveViews(Transform parent, Predicate<GeneratedView> isTarget)
        {
            foreach (GeneratedView view in Views(parent).Where(view => isTarget(view)))
            {
                view.Remove();
            }
        }

        private GeneratedView[] Views() => Views(transform);

        private static GeneratedView[] Views(Transform parent) => parent.Cast<Transform>()
            .Select(child => child.GetComponent<GeneratedView>())
            .Where(view => view != null && !view.IsRemoved).ToArray();
    }
}
