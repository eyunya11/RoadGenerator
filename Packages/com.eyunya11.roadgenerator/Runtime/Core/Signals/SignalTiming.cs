using System;

namespace RoadGenerator.Core
{
    /// <summary>信号の秒数の標準。長さは横断歩道の長さ（m）で、歩く速さは秒速1 mとする。</summary>
    internal static class SignalTiming
    {
        public const double MainGreen = 40;
        public const double OtherGreen = 25;
        public const double Yellow = 3;
        public const double AllRed = 2;

        /// <summary>歩行者が赤になってから、車が黄になるまで。</summary>
        public const double WalkMargin = 2;

        /// <summary>歩行者の青の、いちばん短い秒数。</summary>
        private const double ShortestWalk = 5;

        private const double ShortestFlash = 4;

        /// <summary>歩行者の青の点滅の秒数。</summary>
        public static double FlashFor(double length) =>
            Math.Max(ShortestFlash, Math.Ceiling(Math.Round(length / 2, 6)));

        /// <summary>歩行者を先に通すときの、青の秒数。</summary>
        public static double WalkFor(double length) => Math.Max(ShortestWalk, length);

        /// <summary>青と点滅の間に渡りきれる、番の青の秒数。</summary>
        public static double ShortestGreenFor(double length) =>
            Math.Max(length, FlashFor(length) + ShortestWalk) + WalkMargin;

        /// <returns>手で決めた秒数。使えなければ <paramref name="automatic"/>。</returns>
        public static double Choose(double chosen, double automatic) =>
            chosen > 0 && SignalEdit.IsSeconds(chosen) ? chosen : automatic;
    }
}
