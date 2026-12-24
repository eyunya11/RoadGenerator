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
        private static readonly RoadTypeLibrary StandardTypes = new RoadTypeLibrary(StandardRoadTypes.All);

        [SerializeField] private RoadNetwork _network = new RoadNetwork();
        [SerializeField] private RoadTypeCatalog _types;
        [SerializeField] private RoadMaterialSet _materials;
        [SerializeField] private MeshQuality _quality = new MeshQuality();

        [NonSerialized] private IReadOnlyList<NetworkProblem> _problems = Array.Empty<NetworkProblem>();
        [NonSerialized] private string _reported = "";

        public RoadNetwork Network
        {
            get => _network;
            set
            {
                _network = value;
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

        /// <summary>形の細かさ。中の項目を直接変えたら、<see cref="RebuildAll"/> を呼ぶ。</summary>
        public MeshQuality Quality
        {
            get => _quality;
            set
            {
                _quality = value;
                RebuildAll();
            }
        }

        /// <summary>最後に全部を作り直したときに見つけた問題。</summary>
        public IReadOnlyList<NetworkProblem> Problems => _problems;

        private IRoadTypeSource TypeSource => _types != null ? _types : (IRoadTypeSource)StandardTypes;

        /// <summary>すべての道路を作り直す。無効なときは何もしない。</summary>
        public void RebuildAll()
        {
            if (!isActiveAndEnabled)
            {
                return;
            }

            RemoveViews();
            _problems = RoadNetworkValidator.Validate(_network, TypeSource);
            if (_network.Version > RoadNetwork.CurrentVersion)
            {
                return;
            }

            // 同じ番号の道路があれば、先のものだけを使う。
            foreach (Road road in _network.Roads.GroupBy(road => road.Id).Select(same => same.First()))
            {
                Show(road);
            }
        }

        private void OnEnable()
        {
            RebuildAll();
            string text = string.Join("\n", _problems.Select(ProblemText.For));
            if (text != "" && text != _reported)
            {
                Debug.LogWarning($"道路網「{name}」に問題があります。\n{text}", this);
            }

            _reported = text;
        }

        private void OnDisable() => RemoveViews();

        private void Show(Road road)
        {
            RoadShape shape = RoadShapeBuilder.Build(_network, road, TypeSource);
            if (shape == null)
            {
                return;
            }

            RoadType type = TypeSource.Find(road.TypeId);
            bool isMissing = type == null || !type.IsValid;
            RoadView.Create(transform, road, shape, type, _quality, surface =>
                _materials == null ? null : isMissing ? _materials.Missing : _materials.For(surface));
        }

        // 道路網を複製すると表示も写るので、覚えているものだけでなく、子をすべて調べて消す。
        private void RemoveViews()
        {
            for (int i = transform.childCount - 1; i >= 0; i--)
            {
                if (transform.GetChild(i).TryGetComponent(out RoadView view))
                {
                    view.Remove();
                }
            }
        }
    }
}
