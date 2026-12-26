using System;
using System.Collections.Generic;
using System.Linq;
using RoadGenerator.Core;

namespace RoadGenerator.UnityEditorTools
{
    /// <summary>引いている間に、画面に出す文。</summary>
    public static class DrawingText
    {
        private const double SmallestAngle = 1;
        private const double SmallestGrade = 0.001;
        private const double SamePoint = 0.01;

        /// <summary>交差点になっていない重なりの印に、マウスを近づけたとき。</summary>
        public const string Overlap = "重なり（右クリックで交差点にできる）";

        /// <summary>メニューや一覧に出す名前。Unityは半角の「/」を階層の区切りとして扱うので、全角にする。</summary>
        public static string InMenu(string name) => name?.Replace('/', '／');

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

        /// <summary>つかんで動かすと、どうなるか。</summary>
        public static string GripHint(GripKind kind) => kind switch
        {
            GripKind.End => "端を動かす",
            GripKind.Corner => "角を動かす",
            GripKind.Line => "ここから曲げる",
            GripKind.Curve => "半径を変える",
            GripKind.FreeStart => "カーブの始まり",
            GripKind.FreeEnd => "カーブの終わり",
            _ => "曲がり方",
        };

        /// <summary>つかんで動かしている間の、マウスの横の文。</summary>
        /// <param name="preview">まだ動いていなければ null。</param>
        /// <param name="snap">吸い付かないものをつかんでいれば null。</param>
        /// <param name="offset">つかんだ所から動いた分。</param>
        public static string DragLabel(EditPreview preview, RoadGrip grip, SnapResult snap, Vec3 offset)
        {
            if (preview == null)
            {
                return GripHint(grip.Kind);
            }

            if (preview.Error != EditError.None)
            {
                return Error(preview.Error);
            }

            // いくつも動かしたときは、道路の番号が付かない。
            if (preview.RoadId == 0)
            {
                return $"{offset.Plan.Length:F1} m";
            }

            string text = grip.Kind switch
            {
                GripKind.End => EndLength(preview, grip),
                GripKind.Corner => AroundCorner(preview, grip, offset),
                GripKind.Line => AroundCorner(preview, grip, offset),
                GripKind.Curve => Radius(preview, grip.CornerIndex),
                _ => GripHint(grip.Kind),
            };
            string name = snap == null ? "" : Snap(snap.Kind, snap.Second);
            return name == "" || text == "" ? name + text : $"{name}\n{text}";
        }

        /// <summary>端から、隣の点まで。つながってまとまったら空。</summary>
        private static string EndLength(EditPreview preview, RoadGrip grip)
        {
            Road road = preview.Network.FindRoad(grip.RoadId);
            RoadNode end = preview.Network.FindNode(grip.Point.NodeId);
            bool isStart = road?.StartNodeId == grip.Point.NodeId;
            if (road == null || end == null || (!isStart && road.EndNodeId != grip.Point.NodeId))
            {
                return "";
            }

            Vec3 next = PointAt(preview.Network, road, isStart ? 0 : road.Corners.Count - 1);
            return $"{(next.Plan - end.Position.Plan).Length:F1} m";
        }

        private static string AroundCorner(EditPreview preview, RoadGrip grip, Vec3 offset)
        {
            Road road = preview.Network.FindRoad(grip.RoadId);
            int index = grip.CornerIndex;
            Vec3 corner = grip.Position + offset;

            // まっすぐに戻した角は、なくなっている。
            if (road == null || index >= road.Corners.Count
                || (road.Corners[index].Position - corner).Length > SamePoint)
            {
                return "";
            }

            double before = (corner.Plan - PointAt(preview.Network, road, index - 1).Plan).Length;
            double after = (PointAt(preview.Network, road, index + 1).Plan - corner.Plan).Length;
            string radius = Radius(preview, index);
            return $"前 {before:F1} m  後 {after:F1} m" + (radius == "" ? "" : $"  {radius}");
        }

        private static string Radius(EditPreview preview, int index)
        {
            SolvedCorner solved = preview.Shape?.Plan.Corners.FirstOrDefault(corner => corner.Index == index);
            Road road = preview.Network.FindRoad(preview.RoadId);
            if (solved == null || double.IsInfinity(solved.Radius) || road == null)
            {
                return "";
            }

            bool isLargest = road.Corners[index].Mode == CornerMode.Largest;
            return $"半径 {solved.Radius:F1} m" + (isLargest ? "（いつも最大）" : "");
        }

        /// <summary>角の位置。番号が角の外なら、道路の端。</summary>
        private static Vec3 PointAt(RoadNetwork network, Road road, int index) =>
            index < 0 ? network.FindNode(road.StartNodeId).Position
            : index < road.Corners.Count ? road.Corners[index].Position
            : network.FindNode(road.EndNodeId).Position;

        public static string Warning(RoadWarning warning) => warning.Kind switch
        {
            RoadWarningKind.SmallRadius => $"半径 {warning.Value:F1} m は目安の {warning.Limit:F0} m より小さい",
            RoadWarningKind.SteepGrade =>
                $"勾配 {warning.Value * 100:F1} % は目安の {warning.Limit * 100:F0} % より急",
            RoadWarningKind.Widened => "道路の幅に合わせて半径を広げた",
            RoadWarningKind.Shortened => "直線が足りず半径を縮めた",
            RoadWarningKind.Pinched => "カーブの内側がとがっている",
            RoadWarningKind.Folded => "ほぼ真後ろへ折り返している",
            RoadWarningKind.ManyMouths => $"道路が{warning.Value:F0}本集まっている（目安は{warning.Limit:F0}本まで）",
            RoadWarningKind.SharpCrossing =>
                $"交わる角度 {Degrees(warning.Value)}度 は目安の{Degrees(warning.Limit)}度より小さい",
            RoadWarningKind.TooSharpCrossing =>
                $"交わる角度が{Degrees(warning.Limit)}度より小さいので、交差点にしない",
            RoadWarningKind.SteepJunction =>
                $"交差点のそばの勾配 {warning.Value * 100:F1} % は目安の{warning.Limit * 100:F1} % より急",
            RoadWarningKind.LowClearance =>
                $"上の道路との間が {warning.Value:F1} m しかない（目安は{warning.Limit:F1} m）",
            RoadWarningKind.ShortCorner => "道路が短く、角を小さくした",
            RoadWarningKind.HeightMismatch => $"交わる道路の高さが {warning.Value:F2} m ずれている",
            RoadWarningKind.NoRoomForEquipment => "道路が短く、横断歩道、停止線、「止まれ」の一部が入らない",
            RoadWarningKind.HiddenCrosswalk => "交差点か道路の端に近く、横断歩道を描けない",
            _ => "",
        };

        private static string Degrees(double radians) => $"{radians * 180 / Math.PI:F0}";

        public static string Slope(SlopeKind kind) => kind switch
        {
            SlopeKind.Even => "一定の勾配",
            SlopeKind.EaseEnds => "両端をなだらかに",
            SlopeKind.Hill => "山なり・くぼみ",
            _ => "隣の道路に合わせる",
        };

        /// <summary>いちばん急な勾配が、どう変わるか。上りか下りかは区別しない。</summary>
        /// <param name="before">なければ null。</param>
        /// <param name="after">なければ null。</param>
        public static string GradeChange(RoadProfile before, RoadProfile after)
        {
            string[] grades = new[] { before, after }.Where(profile => profile != null)
                .Select(profile => $"{Math.Abs(profile.SteepestGrade) * 100:F1} %").ToArray();
            return grades.Length == 0 ? "" : $"いちばん急な勾配 {string.Join(" → ", grades)}";
        }

        /// <summary>道路を作れない理由。</summary>
        public static string Error(EditError error) => error switch
        {
            EditError.None => "",
            EditError.UnknownType => "道路の種類がありません。設定画面で種類の一覧を選んでください",
            EditError.TooShort => "短すぎて道路を作れません",
            EditError.NoPath => "ひと続きの道路か、その上の点を2つ選んでください",
            EditError.AttachedEnd => "区間の中に、道路の途中に付いた端があります。その端を含まない所を選んでください",
            EditError.TooSharp => "ほぼ真後ろへ折り返すので、道路を作れません",
            EditError.NoRoom => "道路の端、交差点、ほかの横断歩道に近すぎます",
            EditError.OutOfRange => "使えない秒数か時刻です",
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
