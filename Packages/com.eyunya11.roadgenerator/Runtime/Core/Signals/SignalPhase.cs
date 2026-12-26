using System;
using System.Collections.Generic;
using System.Linq;

namespace RoadGenerator.Core
{
    /// <summary>信号の番。同じときに青になる口の集まり。</summary>
    public sealed class SignalPhase
    {
        private readonly int[] _mouths;
        private readonly int[] _crosswalks;

        /// <param name="longest">いちばん長い横断歩道の長さ。なければ0。</param>
        /// <param name="green">手で決めたか、標準の青の秒数。歩行者だけの番では0。</param>
        internal SignalPhase(
            IReadOnlyList<int> mouths, IReadOnlyList<int> crosswalks, bool isMain, double longest, double green)
        {
            _mouths = mouths.ToArray();
            _crosswalks = crosswalks.ToArray();
            IsMain = isMain;
            Flash = crosswalks.Count == 0 ? 0 : SignalTiming.FlashFor(longest);
            ShortestGreen = crosswalks.Count == 0 ? 0 : SignalTiming.ShortestGreenFor(longest);
            Green = Math.Max(green, ShortestGreen);
            IsExtended = _mouths.Length > 0 && green < ShortestGreen;
        }

        /// <summary>車が青になる口の番号。歩行者だけの番では空。</summary>
        public IReadOnlyList<int> Mouths => _mouths;

        /// <summary>歩行者が青になる横断歩道の、口の番号。</summary>
        public IReadOnlyList<int> Crosswalks => _crosswalks;

        /// <summary>主の道路の番か。</summary>
        public bool IsMain { get; }

        /// <summary>青の秒数。歩行者が渡りきれるように、延ばしてある。</summary>
        public double Green { get; }

        /// <summary>歩行者が渡りきれるように、車の青を延ばしたか。</summary>
        public bool IsExtended { get; }

        /// <summary>歩行者が渡りきるのに要る、青の秒数。横断歩道がなければ0。</summary>
        public double ShortestGreen { get; }

        /// <summary>歩行者の青の点滅の秒数。</summary>
        internal double Flash { get; }

        internal bool HasMouth(int mouth) => Array.IndexOf(_mouths, mouth) >= 0;

        internal bool HasCrosswalk(int mouth) => Array.IndexOf(_crosswalks, mouth) >= 0;

        internal bool HasSameTiming(SignalPhase other) =>
            IsMain == other.IsMain && Mouths.Any() == other.Mouths.Any() && Green == other.Green;
    }
}
