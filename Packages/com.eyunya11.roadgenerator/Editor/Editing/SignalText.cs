using System;
using System.Globalization;
using System.Text;
using RoadGenerator.Core;

namespace RoadGenerator.UnityEditorTools
{
    /// <summary>信号の設定を画面に出すときの名前と、入力の読み方。</summary>
    internal static class SignalText
    {
        public const string BadSeconds = "0より大きく600以下の秒数を入れてください";
        public const string BadTime = "時刻は 23:20 の形で入れてください";
        public const string SameTimes = "点滅の始まりと終わりを、違う時刻にしてください";
        public const string NotSignal = "種類を「信号」にすると使えます";

        private const double LongestSeconds = 600;
        private const int MinutesInHour = 60;
        private const int HoursInDay = 24;

        public static string Style(SignalStyle style) => style == SignalStyle.Vertical ? "縦型" : "横型";

        public static string Age(SignalAge age) => age switch
        {
            SignalAge.Auto => "自動",
            SignalAge.New => "新しい型",
            _ => "古い型",
        };

        /// <summary>道路網の全体の設定での名前。</summary>
        public static string Ages(SignalAge age) => age switch
        {
            SignalAge.Auto => "混ぜる",
            SignalAge.New => "新しい型だけ",
            _ => "古い型だけ",
        };

        /// <param name="value">0なら自動で、空にする。</param>
        public static string Seconds(double value) =>
            value == 0 ? "" : value.ToString("0.##", CultureInfo.InvariantCulture);

        /// <param name="hours">0時からの時間。0なら自動で、空にする。</param>
        public static string Time(double hours)
        {
            if (hours == 0)
            {
                return "";
            }

            int minutes = (int)Math.Round(hours * MinutesInHour) % (HoursInDay * MinutesInHour);
            return $"{minutes / MinutesInHour}:{minutes % MinutesInHour:00}";
        }

        /// <returns>秒数。空なら、自動を表す0。使えない入力なら null。</returns>
        public static double? ReadSeconds(string input)
        {
            string text = Normalize(input);
            return text == "" ? 0
                : double.TryParse(text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out double value)
                    && value > 0 && value <= LongestSeconds ? value : (double?)null;
        }

        /// <returns>0時からの時間。0時は24にする。空なら、自動を表す0。使えない入力なら null。</returns>
        public static double? ReadTime(string input)
        {
            string text = Normalize(input);
            if (text == "")
            {
                return 0;
            }

            string[] parts = text.Split(':');
            if (parts.Length != 2 || parts[1].Length != 2 || !TryRead(parts[0], HoursInDay, out int hours)
                || !TryRead(parts[1], MinutesInHour, out int minutes))
            {
                return null;
            }

            return hours + minutes == 0 ? HoursInDay : hours + minutes / (double)MinutesInHour;
        }

        private static bool TryRead(string text, int limit, out int value) =>
            int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out value) && value < limit;

        // 全角の数字と記号も受け付ける。
        private static string Normalize(string input) => (input ?? "").Normalize(NormalizationForm.FormKC).Trim();
    }
}
