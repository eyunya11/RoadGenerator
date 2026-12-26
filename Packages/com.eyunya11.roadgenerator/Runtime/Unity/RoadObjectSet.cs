using System;
using RoadGenerator.Core;
using UnityEngine;

namespace RoadGenerator.UnityRuntime
{
    /// <summary>
    /// 道路と交差点に置く物の、モデルの組。モデルは、原点を根元にする。Z軸の正の向きは、街路樹と街灯では車道側、
    /// 標識では板の表にする。
    /// </summary>
    [CreateAssetMenu(menuName = "Road Generator/置く物のモデルの組", fileName = "RoadObjectSet")]
    public sealed class RoadObjectSet : ScriptableObject
    {
        [SerializeField] private GameObject _streetTree;
        [SerializeField] private GameObject _streetLight;
        [SerializeField] private GameObject _stopSign;
        [SerializeField] private GameObject _stopSignEnglish;

        /// <returns>欄が空なら null。</returns>
        public GameObject For(RoadObjectKind kind) => kind switch
        {
            RoadObjectKind.StreetTree => _streetTree,
            RoadObjectKind.StreetLight => _streetLight,
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null),
        };

        /// <returns>標識の欄が片方だけ空なら、もう片方を使う。どちらも空なら null。</returns>
        public GameObject For(JunctionObjectKind kind) => kind switch
        {
            JunctionObjectKind.StopSign => _stopSign != null ? _stopSign : _stopSignEnglish,
            JunctionObjectKind.StopSignEnglish => _stopSignEnglish != null ? _stopSignEnglish : _stopSign,
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null),
        };

        private void OnValidate() => RoadNetworkComponent.MarkAllDirty();
    }
}
