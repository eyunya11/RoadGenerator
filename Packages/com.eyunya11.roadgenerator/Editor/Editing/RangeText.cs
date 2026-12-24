using RoadGenerator.Core;

namespace RoadGenerator.UnityEditorTools
{
    /// <summary>場所ごとの変更の、名前と文。</summary>
    public static class RangeText
    {
        /// <summary>何をどちら側で変えるか。</summary>
        public static string Name(RoadRange range) => WithSide(range, range.Kind switch
        {
            RangeKind.NoKerb => "縁石なし",
            RangeKind.NoSidewalk => "歩道なし",
            RangeKind.CenterLine => "中央線",
            RangeKind.LaneLine => "車線の境界線",
            RangeKind.OuterLine => "外側線",
            RangeKind.Form => Form(range.Form),
            _ => Object(range.Object) + (range.IsOn ? "あり" : "なし"),
        });

        /// <summary>名前と長さ。</summary>
        public static string Label(RoadRange range) => $"{Name(range)} {range.End - range.Start:F1} m";

        /// <summary>名前と、始まりから終わりまで。</summary>
        public static string Row(RoadRange range) => $"{Name(range)} {range.Start:F1}〜{range.End:F1} m";

        /// <summary>範囲を足すときの、メニューの文。</summary>
        public static string Adding(RoadRange range) => WithSide(range, range.Kind switch
        {
            RangeKind.NoKerb => "縁石なし",
            RangeKind.NoSidewalk => "歩道なし",
            RangeKind.CenterLine => "中央線を変える",
            RangeKind.LaneLine => "車線の境界線を変える",
            RangeKind.OuterLine => "外側線を変える",
            RangeKind.Form => "地面・高架・トンネルを変える",
            _ => Object(range.Object) + (range.IsOn ? "を置く" : "をなくす"),
        });

        public static string Side(RoadSide side) =>
            side == RoadSide.Left ? "左" : side == RoadSide.Right ? "右" : "両側";

        public static string Form(RoadForm form) => form switch
        {
            RoadForm.Auto => "自動",
            RoadForm.Ground => "地面",
            RoadForm.Bridge => "高架",
            _ => "トンネル",
        };

        public static string Object(RoadObjectKind kind) => kind == RoadObjectKind.StreetTree ? "街路樹" : "街灯";

        private static string WithSide(RoadRange range, string text) =>
            RangeEditing.HasSide(range.Kind) ? $"{text}（{Side(range.Side)}）" : text;
    }
}
