namespace RoadGenerator.Core
{
    /// <summary>読み込んだ道路網の問題。</summary>
    public enum NetworkProblemKind
    {
        /// <summary>このツールより新しい版で保存されている。読み込まず、上書きもしない。</summary>
        NewerVersion,

        /// <summary>道路の端の点がない。</summary>
        MissingNode,

        /// <summary>道路の種類がないか、種類の設定がおかしい。代わりの種類で表示する。</summary>
        MissingType,

        /// <summary>数値でない値か、無限大がある。</summary>
        InvalidNumber,

        /// <summary>同じ番号が2つ以上ある。点どうし、道路どうしなら、先にあるものだけを使う。</summary>
        DuplicateId,

        /// <summary>点が付いている道路がない。</summary>
        MissingHostRoad,

        /// <summary>交わる道路がない。その交わりは使わない。</summary>
        MissingCrossingRoad,

        /// <summary>交わりの場所が、道路の外にある。その交わりは使わない。</summary>
        CrossingOffRoad,

        /// <summary>横断歩道の道路がない。その横断歩道は使わない。</summary>
        MissingCrosswalkRoad,

        /// <summary>横断歩道の場所が、道路の外にある。その横断歩道は使わない。</summary>
        CrosswalkOffRoad,

        /// <summary>設備を手で変えた交差点の、点か交わりがない。その変更は使わない。</summary>
        MissingJunctionPlace,
    }
}
