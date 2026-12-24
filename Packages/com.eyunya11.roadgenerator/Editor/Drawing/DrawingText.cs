using System;
using System.Collections.Generic;
using RoadGenerator.Core;

namespace RoadGenerator.UnityEditorTools
{
    /// <summary>引いている間に、画面に出す文。</summary>
    public static class DrawingText
    {
        private const double SmallestAngle = 1;
        private const double SmallestGrade = 0.001;

        /// <summary>何に吸い付いたか。吸い付いていなければ空。</summary>
        public static string Snap(SnapKind kind, SnapKind second) =>
            second == SnapKind.None ? Name(kind) : $"{Name(kind)} と {Name(second)}";

        /// <summary>長さ、角度、半径、勾配、高さの上げ下げ。目立つほど変わっていないものは省く。</summary>
        /// <param name="preview">置いた点がなければ null。</param>
        public static string Label(DrawingPreview preview, double heightOffset)
        {
            var parts = new List<string>();
            if (preview != null)
            {
                parts.Add($"{preview.Length:F1} m");
                double angle = preview.Angle * 180 / Math.PI;
                if (Math.Abs(angle) >= SmallestAngle)
                {
                    parts.Add($"{(angle > 0 ? "左" : "右")} {Math.Abs(angle):F0}°");
                }

                if (!double.IsInfinity(preview.Radius))
                {
                    parts.Add($"半径 {preview.Radius:F1} m");
                }

                if (Math.Abs(preview.Grade) >= SmallestGrade)
                {
                    parts.Add($"{(preview.Grade > 0 ? "上り" : "下り")} {Math.Abs(preview.Grade) * 100:F1} %");
                }
            }

            if (heightOffset != 0)
            {
                parts.Add($"高さ {heightOffset:+0.##;-0.##} m");
            }

            return string.Join("  ", parts);
        }

        public static string Warning(RoadWarning warning) => warning.Kind switch
        {
            RoadWarningKind.SmallRadius => $"半径 {warning.Value:F1} m は目安の {warning.Limit:F0} m より小さい",
            RoadWarningKind.SteepGrade =>
                $"勾配 {warning.Value * 100:F1} % は目安の {warning.Limit * 100:F0} % より急",
            RoadWarningKind.Widened => "道路の幅に合わせて半径を広げた",
            RoadWarningKind.Shortened => "直線が足りず半径を縮めた",
            RoadWarningKind.Pinched => "カーブの内側がとがっている",
            RoadWarningKind.Folded => "ほぼ真後ろへ折り返している",
            _ => "",
        };

        /// <summary>道路を作れない理由。</summary>
        public static string Error(EditError error) => error switch
        {
            EditError.None => "",
            EditError.UnknownType => "道路の種類がありません。設定画面で種類の一覧を選んでください",
            EditError.TooShort => "短すぎて道路を作れません",
            _ => "道路を作れません",
        };

        private static string Name(SnapKind kind) => kind switch
        {
            SnapKind.RoadEnd => "道路の端",
            SnapKind.RoadMiddle => "道路の途中",
            SnapKind.RoadSquare => "道路に直角",
            SnapKind.Straight => "まっすぐ",
            SnapKind.Square => "直角",
            SnapKind.Diagonal => "45度",
            SnapKind.Parallel => "近くの道路と平行",
            SnapKind.ParallelSquare => "近くの道路に直角",
            SnapKind.Extension => "延長線",
            SnapKind.SameLength => "前と同じ長さ",
            SnapKind.AxisX => "X方向",
            SnapKind.AxisZ => "Z方向",
            SnapKind.Original => "元の向き",
            _ => "",
        };
    }
}
