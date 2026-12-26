using System.Collections.Generic;
using System.Linq;

namespace RoadGenerator.Core
{
    /// <summary>信号の番と秒数。1周の中の秒数から、色を求める。</summary>
    public sealed class SignalPlan
    {
        internal SignalPlan(IReadOnlyList<SignalPhase> phases, double yellow, double allRed)
        {
            Phases = phases;
            Yellow = yellow;
            AllRed = allRed;
            Cycle = phases.Sum(LengthOf);
        }

        /// <summary>青になる順。主の道路が最初。</summary>
        public IReadOnlyList<SignalPhase> Phases { get; }

        public double Yellow { get; }

        /// <summary>番と番の間の、すべての口が赤になる秒数。</summary>
        public double AllRed { get; }

        /// <summary>1周の秒数。</summary>
        public double Cycle { get; }

        /// <returns>信号でないか、色を変えるものが1つもなければ null。</returns>
        public static SignalPlan Create(Junction junction) => SignalPlanner.Create(junction);

        /// <summary>車用の信号の色。</summary>
        /// <param name="mouth">口の番号。</param>
        /// <param name="second">1周の中の秒数。</param>
        /// <param name="extra">最初の番の青を延ばす秒数。</param>
        /// <returns>入る車線のない口では <see cref="SignalLight.Off"/>。</returns>
        public SignalLight CarAt(int mouth, double second, double extra = 0)
        {
            if (!Phases.Any(phase => phase.Mouths.Contains(mouth)))
            {
                return SignalLight.Off;
            }

            (SignalPhase current, double at, double green) = Find(second, extra);
            return current?.Mouths.Contains(mouth) != true ? SignalLight.Red
                : at < green ? SignalLight.Green
                : at < green + Yellow ? SignalLight.Yellow
                : SignalLight.Red;
        }

        /// <summary>歩行者用の信号の色。</summary>
        /// <returns>横断歩道のない口では <see cref="SignalLight.Off"/>。</returns>
        public SignalLight WalkAt(int mouth, double second, double extra = 0)
        {
            if (!HasCrosswalk(mouth))
            {
                return SignalLight.Off;
            }

            (SignalPhase current, double at, double green) = Find(second, extra);
            double end = green - SignalTiming.WalkMargin;
            return current?.Crosswalks.Contains(mouth) != true || at >= end ? SignalLight.Red
                : at < end - current.Flash ? SignalLight.Green
                : SignalLight.FlashingGreen;
        }

        /// <summary>その口の車が青になる、1周の中の秒数。</summary>
        /// <returns>青にならない口では null。</returns>
        internal double? StartOf(int mouth)
        {
            double start = 0;
            foreach (SignalPhase phase in Phases)
            {
                if (phase.Mouths.Contains(mouth))
                {
                    return start;
                }

                start += LengthOf(phase);
            }

            return null;
        }

        internal bool HasCrosswalk(int mouth) => Phases.Any(phase => phase.Crosswalks.Contains(mouth));

        /// <summary>近い信号と、色をそろえられるか。</summary>
        internal bool HasSameTiming(SignalPlan other) =>
            Yellow == other.Yellow && AllRed == other.AllRed && Phases.Count == other.Phases.Count
            && Phases.Zip(other.Phases, (a, b) => a.HasSameTiming(b)).All(isSame => isSame);

        /// <returns>番と、その番が始まってからの秒数と、延ばしたあとの青の秒数。</returns>
        private (SignalPhase Phase, double At, double Green) Find(double second, double extra)
        {
            foreach (SignalPhase phase in Phases)
            {
                double length = LengthOf(phase) + extra;
                if (second < length)
                {
                    return (phase, second, phase.Green + extra);
                }

                second -= length;
                extra = 0;
            }

            return (null, 0, 0);
        }

        private double LengthOf(SignalPhase phase) => phase.Green + (phase.Mouths.Count > 0 ? Yellow : 0) + AllRed;
    }
}
