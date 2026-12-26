using System.Collections.Generic;
using System.Linq;

namespace RoadGenerator.Core
{
    /// <summary>信号の番と秒数。1周の中の秒数から、色を求める。</summary>
    public sealed class SignalPlan
    {
        // 色は毎フレーム、灯器の数だけ読まれるので、読むたびにメモリを使わないように、配列のまま調べる。
        private readonly SignalPhase[] _phases;

        internal SignalPlan(IReadOnlyList<SignalPhase> phases, double yellow, double allRed)
        {
            _phases = phases.ToArray();
            Yellow = yellow;
            AllRed = allRed;
            Cycle = phases.Sum(LengthOf);
        }

        /// <summary>青になる順。主の道路が最初。</summary>
        public IReadOnlyList<SignalPhase> Phases => _phases;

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
            if (PhaseOf(mouth) == null)
            {
                return SignalLight.Off;
            }

            (SignalPhase current, double at, double green) = Find(second, extra);
            return current?.HasMouth(mouth) != true ? SignalLight.Red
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
            return current?.HasCrosswalk(mouth) != true || at >= end ? SignalLight.Red
                : at < end - current.Flash ? SignalLight.Green
                : SignalLight.FlashingGreen;
        }

        /// <summary>その口の車が青になる、1周の中の秒数。</summary>
        /// <returns>青にならない口では null。</returns>
        internal double? StartOf(int mouth)
        {
            double start = 0;
            foreach (SignalPhase phase in _phases)
            {
                if (phase.HasMouth(mouth))
                {
                    return start;
                }

                start += LengthOf(phase);
            }

            return null;
        }

        internal bool HasCrosswalk(int mouth)
        {
            foreach (SignalPhase phase in _phases)
            {
                if (phase.HasCrosswalk(mouth))
                {
                    return true;
                }
            }

            return false;
        }

        /// <returns>その口の車が青になる番。なければ null。</returns>
        internal SignalPhase PhaseOf(int mouth)
        {
            foreach (SignalPhase phase in _phases)
            {
                if (phase.HasMouth(mouth))
                {
                    return phase;
                }
            }

            return null;
        }

        /// <summary>近い信号と、色をそろえられるか。</summary>
        internal bool HasSameTiming(SignalPlan other) =>
            Yellow == other.Yellow && AllRed == other.AllRed && Phases.Count == other.Phases.Count
            && Phases.Zip(other.Phases, (a, b) => a.HasSameTiming(b)).All(isSame => isSame);

        /// <returns>番と、その番が始まってからの秒数と、延ばしたあとの青の秒数。</returns>
        private (SignalPhase Phase, double At, double Green) Find(double second, double extra)
        {
            foreach (SignalPhase phase in _phases)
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
