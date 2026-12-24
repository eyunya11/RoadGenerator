using System.Collections.Generic;
using RoadGenerator.Core;
using UnityEngine;

namespace RoadGenerator.UnityRuntime
{
    /// <summary>道路網で使う種類の一覧。</summary>
    [CreateAssetMenu(menuName = "Road Generator/種類の一覧", fileName = "RoadTypeCatalog")]
    public sealed class RoadTypeCatalog : ScriptableObject, IRoadTypeSource
    {
        [SerializeField] private List<RoadTypeAsset> _types = new List<RoadTypeAsset>();

        /// <summary>
        /// 空の欄があってもよい。同じ番号の種類があれば、先のものを使う。
        /// コードから変えたら、道路網の <see cref="RoadNetworkComponent.RebuildAll"/> を呼ぶ。
        /// </summary>
        public List<RoadTypeAsset> Types => _types;

        public RoadType Find(string id)
        {
            foreach (RoadTypeAsset asset in _types)
            {
                if (asset != null && asset.Type.Id == id)
                {
                    return asset.Type;
                }
            }

            return null;
        }

        private void OnValidate() => RoadNetworkComponent.MarkAllDirty();
    }
}
