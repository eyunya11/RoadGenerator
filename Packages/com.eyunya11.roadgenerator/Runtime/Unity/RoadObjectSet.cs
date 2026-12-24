using System;
using RoadGenerator.Core;
using UnityEngine;

namespace RoadGenerator.UnityRuntime
{
    /// <summary>道路に沿って並べる物の、モデルの組。モデルは、原点を根元に、Z軸の正の向きを車道側にする。</summary>
    [CreateAssetMenu(menuName = "Road Generator/置く物のモデルの組", fileName = "RoadObjectSet")]
    public sealed class RoadObjectSet : ScriptableObject
    {
        [SerializeField] private GameObject _streetTree;
        [SerializeField] private GameObject _streetLight;

        /// <returns>欄が空なら null。</returns>
        public GameObject For(RoadObjectKind kind) => kind switch
        {
            RoadObjectKind.StreetTree => _streetTree,
            RoadObjectKind.StreetLight => _streetLight,
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null),
        };

        private void OnValidate() => RoadNetworkComponent.MarkAllDirty();
    }
}
