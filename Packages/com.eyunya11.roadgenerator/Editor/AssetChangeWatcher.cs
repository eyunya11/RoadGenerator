using System;
using System.Collections.Generic;
using System.Linq;
using RoadGenerator.Core;
using RoadGenerator.UnityRuntime;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace RoadGenerator.UnityEditorTools
{
    /// <summary>
    /// アセットの OnValidate では分からない変化で、道路を作り直す。種類や材質のアセットが消されたときと、
    /// 街路樹などのモデルが直されたり消されたりしたとき。
    /// </summary>
    internal sealed class AssetChangeWatcher : AssetPostprocessor
    {
        private static void OnPostprocessAllAssets(
            string[] imported, string[] deleted, string[] moved, string[] movedFrom)
        {
            bool isAnyLost = deleted.Any(path => path.EndsWith(".asset") || path.EndsWith(".mat"));
            var models = new HashSet<string>(
                imported.Where(path => AssetDatabase.GetMainAssetTypeAtPath(path) == typeof(GameObject)));
            if (deleted.Length == 0 && models.Count == 0)
            {
                return;
            }

            foreach (RoadNetworkComponent component in
                Object.FindObjectsByType<RoadNetworkComponent>(FindObjectsSortMode.None))
            {
                if (isAnyLost || UsesAny(component.Objects, models))
                {
                    component.MarkDirty();
                }
            }
        }

        /// <summary>組の中に、直されたモデルか、消されたモデルがあるか。</summary>
        private static bool UsesAny(RoadObjectSet set, ICollection<string> changed) =>
            set != null && ((RoadObjectKind[])Enum.GetValues(typeof(RoadObjectKind))).Select(set.For).Any(model =>
                model == null
                    ? !ReferenceEquals(model, null)
                    : changed.Count > 0
                        && AssetDatabase.GetDependencies(AssetDatabase.GetAssetPath(model)).Any(changed.Contains));
    }
}
