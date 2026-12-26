using System;
using System.Linq;

namespace RoadGenerator.Core
{
    /// <summary>信号の1日の動き。時刻は、0時からの秒数で表す。</summary>
    public sealed class SignalDay
    {
        private const double Hour = 3600;
        private const double FullDay = SignalEdit.HoursInDay * Hour;

        /// <summary>1日の動きを始める、手で変えないときの時間。</summary>
        private const double Morning = 5;

        private const double EarliestNight = 23;
        private const int NightMinutes = 60;
        private const uint NightPurpose = 1;
        private const int MostLanes = 2;
        private const double Rounding = 1e-9;

        private readonly SignalPlan _plan;

        // 昼の始まりの時刻と、昼の秒数。
        private readonly double _start;
        private readonly double _length;

        /// <param name="offset">近い信号とそろえるために、動きを遅らせる秒数。<see cref="SignalNeighbors.OffsetOf"/> で求める。</param>
        public SignalDay(SignalPlan plan, Junction junction, double offset)
        {
            _plan = plan;
            Offset = offset;
            SignalEdit edit = junction.Outline.Equipment.Signal;
            double start = ChooseHour(edit.NightStart, AutomaticNightStart(junction)) * Hour;
            double end = EndHourOf(edit) * Hour;
            double day = Wrap(start - end);
            FlashesAtNight = (edit.Night == EquipmentChoice.On
                    || (edit.Night == EquipmentChoice.Auto && FlashesAutomatically(junction)))
                && day > 0 && FullDay - day > plan.Yellow + plan.AllRed;
            NightStart = start % FullDay;
            _start = (FlashesAtNight ? end : Morning * Hour) + offset;
            NightEnd = _start % FullDay;
            _length = day - offset;
        }

        /// <summary>動きを遅らせる秒数。</summary>
        public double Offset { get; }

        public bool FlashesAtNight { get; }

        /// <summary>夜の点滅が始まる時刻。</summary>
        public double NightStart { get; }

        /// <summary>夜の点滅が終わり、昼の動きが始まる時刻。<see cref="Offset"/> を含む。</summary>
        public double NightEnd { get; }

        /// <summary>手で変えなければ、夜に点滅させるか。どの道路も、車線が2本までならさせる。</summary>
        public static bool FlashesAutomatically(Junction junction) => junction.Outline.Mouths.All(mouth =>
            mouth.Road.SectionAt(junction.Outline.MouthDistance(mouth)).Bands
                .Count(band => band.Kind == BandKind.Lane) <= MostLanes);

        /// <summary>手で変えなければ点滅が始まる、0時からの時間。</summary>
        public static double AutomaticNightStart(Junction junction) =>
            EarliestNight + Scrambler.Choose(junction.Id, NightPurpose, NightMinutes) / (double)NightMinutes;

        /// <summary>車用の信号の色。</summary>
        /// <param name="mouth">口の番号。</param>
        /// <param name="timeOfDay">0時からの秒数。1日を越えた分と負の数は、1日の中に直す。</param>
        /// <param name="allowsNight">夜の点滅をさせるか。</param>
        public SignalLight CarAt(int mouth, double timeOfDay, bool allowsNight)
        {
            if (TryFindDay(timeOfDay, allowsNight, out double second, out double extra, out double left))
            {
                return _plan.CarAt(mouth, second, extra);
            }

            if (_plan.CarAt(mouth, 0) == SignalLight.Off)
            {
                return SignalLight.Off;
            }

            // 点滅が終わる前に、主を黄にして、すべて赤をはさむ。
            bool isMain = _plan.Phases.Any(phase => phase.IsMain && phase.Mouths.Contains(mouth));
            return left <= _plan.AllRed ? SignalLight.Red
                : left <= _plan.AllRed + _plan.Yellow ? (isMain ? SignalLight.Yellow : SignalLight.Red)
                : isMain ? SignalLight.FlashingYellow : SignalLight.FlashingRed;
        }

        /// <summary>歩行者用の信号の色。</summary>
        public SignalLight WalkAt(int mouth, double timeOfDay, bool allowsNight)
        {
            if (TryFindDay(timeOfDay, allowsNight, out double second, out double extra, out double left))
            {
                return _plan.WalkAt(mouth, second, extra);
            }

            return _plan.HasCrosswalk(mouth) && left <= _plan.AllRed + _plan.Yellow ? SignalLight.Red : SignalLight.Off;
        }

        /// <returns>点滅が終わる、0時からの時間。</returns>
        internal static double EndHourOf(SignalEdit edit) => ChooseHour(edit.NightEnd, Morning);

        /// <summary>昼の動きの中なら、1周の中の秒数を求める。</summary>
        /// <param name="extra">最初の番の青を延ばす秒数。</param>
        /// <param name="left">次の昼の始まりまでの秒数。</param>
        private bool TryFindDay(
            double timeOfDay, bool allowsNight, out double second, out double extra, out double left)
        {
            double since = Wrap(timeOfDay - _start);
            double length = allowsNight && FlashesAtNight ? _length : FullDay;
            left = FullDay - since;
            second = extra = 0;
            if (length < _plan.Cycle)
            {
                // 1周もできないので、1日中点滅させる。
                left = FullDay;
                return false;
            }

            if (since >= length)
            {
                return false;
            }

            // 割りきれずに余った秒数は、最後の1周の、最初の番の青に足す。
            double count = Math.Floor(length / _plan.Cycle + Rounding);
            double index = Math.Min(Math.Floor(since / _plan.Cycle), count - 1);
            second = since - index * _plan.Cycle;
            extra = index == count - 1 ? Math.Max(0, length - count * _plan.Cycle) : 0;
            return true;
        }

        private static double ChooseHour(double chosen, double automatic) =>
            chosen > 0 && SignalEdit.IsHours(chosen) ? chosen : automatic;

        private static double Wrap(double time) => (time % FullDay + FullDay) % FullDay;
    }
}
