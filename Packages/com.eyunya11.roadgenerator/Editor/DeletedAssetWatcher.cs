using System.Linq;
using RoadGenerator.UnityRuntime;
using UnityEditor;
using UnityEngine;

namespace RoadGenerator.UnityEditorTools
{
    /// <summary>種類や材質のアセットが消されたときに、道路を作り直す。消したときは、アセットの OnValidate が呼ばれないため。</summary>
    internal sealed class DeletedAssetWatcher : AssetPostprocessor
    {
        private static void OnPostprocessAllAssets(
            string[] imported, string[] deleted, string[] moved, string[] movedFrom)
        {
            if (!deleted.Any(path => path.EndsWith(".asset") || path.EndsWith(".mat")))
            {
                return;
            }

            foreach (RoadNetworkComponent component in
                Object.FindObjectsByType<RoadNetworkComponent>(FindObjectsSortMode.None))
            {
                component.MarkDirty();
            }
        }
    }
}
