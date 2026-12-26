using System;

namespace RoadGenerator.Core
{
    /// <summary>押しボタン式の横断歩道1つの動き。</summary>
    internal sealed class PushButtonCycle
    {
        /// <summary>押してから、車が黄になるまで。</summary>
        private const double Wait = 8;

        /// <summary>車の青の、いちばん短い秒数。</summary>
        private const double ShortestGreen = 40;

        private readonly double _walk;
        private readonly double _flash;

        // 車が青になってからの秒数。押されていなければ、いちばん短い青の秒数で止める。
        private double _since = ShortestGreen;

        // 車が黄になるときの _since。押されていなければ null。
        private double? _turn;
        private bool _isPressedAgain;

        /// <param name="length">横断歩道の長さ（m）。</param>
        public PushButtonCycle(double length)
        {
            _walk = SignalTiming.WalkFor(length);
            _flash = SignalTiming.FlashFor(length);
        }

        public SignalLight Car =>
            Turned < 0 ? SignalLight.Green : Turned < SignalTiming.Yellow ? SignalLight.Yellow : SignalLight.Red;

        public SignalLight Walk =>
            Turned < WalkStart || Turned >= FlashStart + _flash ? SignalLight.Red
                : Turned < FlashStart ? SignalLight.Green
                : SignalLight.FlashingGreen;

        /// <summary>車が黄になってからの秒数。まだなら負。</summary>
        private double Turned => _turn == null ? -1 : _since - _turn.Value;

        private static double WalkStart => SignalTiming.Yellow + SignalTiming.AllRed;

        private double FlashStart => WalkStart + _walk;

        /// <returns>受け付けたか。</returns>
        public bool Press()
        {
            if (_turn == null)
            {
                _turn = Math.Max(_since + Wait, ShortestGreen);
                return true;
            }

            if (Turned < FlashStart || _isPressedAgain)
            {
                return false;
            }

            _isPressedAgain = true;
            return true;
        }

        public void Advance(double seconds)
        {
            _since += seconds;
            double length = FlashStart + _flash + SignalTiming.AllRed;
            while (Turned >= length)
            {
                _since -= _turn.Value + length;
                _turn = _isPressedAgain ? ShortestGreen : (double?)null;
                _isPressedAgain = false;
            }

            if (_turn == null)
            {
                _since = Math.Min(_since, ShortestGreen);
            }
        }

        /// <summary>長さが変わった横断歩道に、今の動きを引き継ぐ。</summary>
        public PushButtonCycle WithLength(double length) => new PushButtonCycle(length)
        {
            _since = _since,
            _turn = _turn,
            _isPressedAgain = _isPressedAgain,
        };
    }
}
