using System;
using RoadGenerator.Core;
using UnityEngine;

namespace RoadGenerator.UnityRuntime
{
    /// <summary>
    /// 道路と交差点に置く物の、モデルの組。モデルは、原点を根元にする。Z軸の正の向きは、街路樹と街灯では車道側、
    /// 標識、信号の灯器、押しボタンでは表にする。灯器と押しボタンは、柱の根元を原点にして、付く高さに作る。
    /// 灯器には <see cref="SignalHead"/> を付ける。
    /// </summary>
    [CreateAssetMenu(menuName = "Road Generator/置く物のモデルの組", fileName = "RoadObjectSet")]
    public sealed class RoadObjectSet : ScriptableObject
    {
        [SerializeField] private GameObject _streetTree;
        [SerializeField] private GameObject _streetLight;
        [SerializeField] private GameObject _stopSign;
        [SerializeField] private GameObject _stopSignEnglish;

        [Header("信号")]
        [SerializeField] private GameObject _tallPost;
        [SerializeField] private GameObject _shortPost;
        [SerializeField] private GameObject _pushButton;
        [SerializeField] private GameObject _carSignal;
        [SerializeField] private GameObject _carSignalVertical;
        [SerializeField] private GameObject _walkSignal;
        [SerializeField] private GameObject _oldCarSignal;
        [SerializeField] private GameObject _oldCarSignalVertical;
        [SerializeField] private GameObject _oldWalkSignal;

        /// <returns>欄が空なら null。</returns>
        public GameObject For(RoadObjectKind kind) => kind switch
        {
            RoadObjectKind.StreetTree => _streetTree,
            RoadObjectKind.StreetLight => _streetLight,
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null),
        };

        /// <returns>
        /// 標識と灯器の欄が空なら、似たものを使う。灯器では、新旧の違うもの、縦横の違うものの順。どれも空なら null。
        /// </returns>
        public GameObject For(JunctionObjectKind kind) => kind switch
        {
            JunctionObjectKind.StopSign => First(_stopSign, _stopSignEnglish),
            JunctionObjectKind.StopSignEnglish => First(_stopSignEnglish, _stopSign),
            JunctionObjectKind.TallPost => _tallPost,
            JunctionObjectKind.ShortPost => _shortPost,
            JunctionObjectKind.PushButton => _pushButton,
            JunctionObjectKind.CarSignal =>
                First(_carSignal, _oldCarSignal, _carSignalVertical, _oldCarSignalVertical),
            JunctionObjectKind.OldCarSignal =>
                First(_oldCarSignal, _carSignal, _oldCarSignalVertical, _carSignalVertical),
            JunctionObjectKind.CarSignalVertical =>
                First(_carSignalVertical, _oldCarSignalVertical, _carSignal, _oldCarSignal),
            JunctionObjectKind.OldCarSignalVertical =>
                First(_oldCarSignalVertical, _carSignalVertical, _oldCarSignal, _carSignal),
            JunctionObjectKind.WalkSignal => First(_walkSignal, _oldWalkSignal),
            JunctionObjectKind.OldWalkSignal => First(_oldWalkSignal, _walkSignal),
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null),
        };

        private static GameObject First(params GameObject[] models) => Array.Find(models, model => model != null);

        private void OnValidate() => RoadNetworkComponent.MarkAllDirty();
    }
}
