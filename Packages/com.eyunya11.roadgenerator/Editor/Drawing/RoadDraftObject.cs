using RoadGenerator.Core;
using UnityEngine;

namespace RoadGenerator.UnityEditorTools
{
    /// <summary>引いている途中の点を、Ctrl+Zの記録に入れるための入れ物。シーンには保存しない。</summary>
    internal sealed class RoadDraftObject : ScriptableObject
    {
        public RoadDraft Draft = new RoadDraft();

        public static RoadDraftObject Create()
        {
            var created = CreateInstance<RoadDraftObject>();
            created.hideFlags = HideFlags.HideAndDontSave;
            return created;
        }
    }
}
