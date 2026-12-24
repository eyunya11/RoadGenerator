using System;
using RoadGenerator.Core;
using UnityEngine;

namespace RoadGenerator.UnityRuntime
{
    /// <summary>道路の面に使う材質の組。</summary>
    [CreateAssetMenu(menuName = "Road Generator/材質の組", fileName = "RoadMaterialSet")]
    public sealed class RoadMaterialSet : ScriptableObject
    {
        [SerializeField] private Material _asphalt;
        [SerializeField] private Material _whiteLine;
        [SerializeField] private Material _orangeLine;
        [SerializeField] private Material _kerb;
        [SerializeField] private Material _sidewalk;
        [SerializeField] private Material _median;
        [SerializeField] private Material _gutter;
        [SerializeField] private Material _side;
        [SerializeField] private Material _missing;

        /// <summary>種類が見つからない道路に使う材質。</summary>
        public Material Missing => _missing;

        public Material For(SurfaceKind surface) => surface switch
        {
            SurfaceKind.Asphalt => _asphalt,
            SurfaceKind.WhiteLine => _whiteLine,
            SurfaceKind.OrangeLine => _orangeLine,
            SurfaceKind.Kerb => _kerb,
            SurfaceKind.Sidewalk => _sidewalk,
            SurfaceKind.Median => _median,
            SurfaceKind.Gutter => _gutter,
            SurfaceKind.Side => _side,
            _ => throw new ArgumentOutOfRangeException(nameof(surface), surface, null),
        };

        private void OnValidate() => RoadNetworkComponent.MarkAllDirty();
    }
}
