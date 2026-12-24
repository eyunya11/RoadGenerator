using RoadGenerator.Core;
using UnityEngine;

namespace RoadGenerator.UnityRuntime
{
    /// <summary>道路の種類1つ。シーンをまたいで使う。</summary>
    [CreateAssetMenu(menuName = "Road Generator/道路の種類", fileName = "RoadType")]
    public sealed class RoadTypeAsset : ScriptableObject
    {
        [SerializeField] private RoadType _type = new RoadType();

        /// <summary>コードから変えたら、道路網の <see cref="RoadNetworkComponent.RebuildAll"/> を呼ぶ。</summary>
        public RoadType Type
        {
            get => _type;
            set => _type = value;
        }

        private void OnValidate() => RoadNetworkComponent.MarkAllDirty();
    }
}
