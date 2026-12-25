using RoadGenerator.Core;

namespace RoadGenerator.UnityEditorTools
{
    /// <summary>種類を作る画面に出す、名前と文。</summary>
    public static class RoadTypeText
    {
        public static string Band(BandKind kind) => kind switch
        {
            BandKind.Lane => "車線",
            BandKind.Shoulder => "路肩",
            BandKind.Median => "中央分離帯",
            BandKind.Sidewalk => "歩道",
            _ => "側溝",
        };

        public static string Direction(LaneDirection direction) => direction switch
        {
            LaneDirection.Forward => "前",
            LaneDirection.Backward => "後ろ",
            _ => "両方向",
        };

        public static string Line(LineStyle style) => style switch
        {
            LineStyle.Auto => "自動",
            LineStyle.None => "なし",
            LineStyle.Solid => "実線",
            _ => "破線",
        };

        public static string Color(LineColor color) => color == LineColor.White ? "白" : "オレンジ";

        /// <summary>基準と違う点の説明。</summary>
        public static string Note(RoadTypeNote note)
        {
            string place = note.BandIndex >= 0 ? $"左から{note.BandIndex + 1}番目: " : "";
            return place + note.Kind switch
            {
                RoadTypeNoteKind.LaneWidth => Narrow("車線", "道路構造令5条"),
                RoadTypeNoteKind.ShoulderWidth => Narrow("路肩", "道路構造令8条"),
                RoadTypeNoteKind.SidewalkWidth => Narrow("歩道", "道路構造令11条"),
                RoadTypeNoteKind.KerbHeight =>
                    $"縁石の高さ {note.Actual:F2} m は、目安の {note.Limit:F2} m より低い（円滑化省令7条）",
                RoadTypeNoteKind.SidewalkForTrees => Narrow("街路樹を置く歩道", "道路構造令11条"),
                _ => "歩道か側溝が、車線と車線の間にある",
            };

            string Narrow(string name, string source) =>
                $"{name}の幅 {note.Actual:F2} m は、目安の {note.Limit:F2} m より狭い（{source}）";
        }
    }
}
