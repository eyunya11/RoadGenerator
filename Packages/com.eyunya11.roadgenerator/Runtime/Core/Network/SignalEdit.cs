using System;
using System.Linq;

namespace RoadGenerator.Core
{
    /// <summary>信号の、手で変えた所。数字の0は、自動で決めることを表す。</summary>
    [Serializable]
    public class SignalEdit
    {
        /// <summary>1つの色の秒数の上限。</summary>
        internal const double LongestSeconds = 600;

        internal const double HoursInDay = 24;

        public SignalStyle Style;

        public SignalAge Age;

        /// <summary>主の道路の青の秒数。</summary>
        public double MainGreen;

        /// <summary>ほかの道路の青の秒数。</summary>
        public double OtherGreen;

        public double Yellow;

        /// <summary>すべての口が赤になる秒数。</summary>
        public double AllRed;

        /// <summary>夜に点滅させるか。</summary>
        public EquipmentChoice Night;

        /// <summary>点滅が始まる、0時からの時間。0時は24とする。</summary>
        public double NightStart;

        /// <summary>点滅が終わる、0時からの時間。0時は24とする。</summary>
        public double NightEnd;

        /// <summary>何も変えていないか。</summary>
        public bool IsEmpty => IsSame(new SignalEdit());

        public SignalEdit Clone() => (SignalEdit)MemberwiseClone();

        public bool IsSame(SignalEdit other) =>
            Style == other.Style && Age == other.Age && Night == other.Night && Numbers.SequenceEqual(other.Numbers);

        /// <summary>灯器の形が同じか。秒数や夜の点滅は、道路や交差点の形に関わらない。</summary>
        internal bool HasSameHeads(SignalEdit other) => Style == other.Style && Age == other.Age;

        /// <summary>計算に使えない数字があれば、その理由。</summary>
        internal EditError Check()
        {
            if (!Numbers.All(Vec3.IsNumber))
            {
                return EditError.NotFinite;
            }

            bool isInRange = new[] { MainGreen, OtherGreen, Yellow, AllRed }.All(IsSeconds)
                && new[] { NightStart, NightEnd }.All(IsHours);
            return isInRange && (NightStart == 0 || NightStart != NightEnd) ? EditError.None : EditError.OutOfRange;
        }

        internal static bool IsSeconds(double value) => value >= 0 && value <= LongestSeconds;

        internal static bool IsHours(double value) => value >= 0 && value <= HoursInDay;

        private double[] Numbers => new[] { MainGreen, OtherGreen, Yellow, AllRed, NightStart, NightEnd };
    }
}
