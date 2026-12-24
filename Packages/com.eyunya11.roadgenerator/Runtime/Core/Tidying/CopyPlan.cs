using System;

namespace RoadGenerator.Core
{
    /// <summary>平行なコピーの作り方。</summary>
    [Serializable]
    public sealed class CopyPlan
    {
        /// <summary>中心線どうしの間隔（m）。区間の進む向きに見て、正なら右、負なら左に作る。</summary>
        public double Gap;

        /// <summary>元の道路との高さの差（m）。</summary>
        public double Height;

        /// <summary>元の道路と逆の向きにするか。</summary>
        public bool IsReversed;

        /// <summary>種類。空なら、元の道路と同じ。</summary>
        public string TypeId = "";
    }
}
