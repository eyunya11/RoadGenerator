using RoadGenerator.Core;

namespace RoadGenerator.UnityEditorTools
{
    /// <summary>交差点の設備を、画面に出すときの名前。</summary>
    internal static class EquipmentText
    {
        public static string Control(JunctionControl control) => control switch
        {
            JunctionControl.Auto => "自動",
            JunctionControl.Signal => "信号",
            JunctionControl.Stop => "止まれ",
            _ => "なし",
        };

        public static string Kind(EquipmentKind kind) => kind switch
        {
            EquipmentKind.Crosswalk => "横断歩道",
            EquipmentKind.StopLine => "停止線",
            _ => "止まれ",
        };

        public static string SignStyle(StopSignStyle style) => style switch
        {
            StopSignStyle.Mixed => "2種類を混ぜる",
            StopSignStyle.Japanese => "日本語だけ",
            _ => "英語入りだけ",
        };

        public static string Choice(EquipmentChoice choice) => choice switch
        {
            EquipmentChoice.Auto => "自動",
            EquipmentChoice.On => "あり",
            _ => "なし",
        };
    }
}
