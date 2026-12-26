using System;
using System.Collections.Generic;

namespace RoadGenerator.Core
{
    /// <summary>口の横断歩道に合わせて、まわりの縁石を下げる割合を決める。</summary>
    internal sealed class MouthCrosswalk
    {
        private readonly JunctionStretch _stretch;
        private readonly MouthLayout _layout;
        private readonly double _mouthDistance;

        public MouthCrosswalk(JunctionStretch stretch, JunctionArm mouth, MouthLayout layout, double mouthDistance)
        {
            _stretch = stretch;
            Mouth = mouth;
            _layout = layout;
            _mouthDistance = mouthDistance;
        }

        public JunctionArm Mouth { get; }

        /// <summary>横断歩道の交差点側の端から見た、縁石の下がり方が変わる所。外へ向かう順。</summary>
        public IReadOnlyList<double> Breaks => new[]
        {
            -KerbRamp.Length, 0, _layout.CrosswalkWidth, _layout.CrosswalkWidth + KerbRamp.Length,
        };

        /// <summary>縁石の下がり方が変わる、道路に沿った距離。</summary>
        /// <param name="left">縁石の、中心線から左への位置。</param>
        public static IEnumerable<double> BreaksAt(MouthLayout layout, double left)
        {
            double start = layout.CrosswalkStartAt(left);
            yield return start - layout.Sign * KerbRamp.Length;
            yield return start;
            yield return start + layout.Sign * layout.CrosswalkWidth;
            yield return start + layout.Sign * (layout.CrosswalkWidth + KerbRamp.Length);
        }

        /// <summary>横断歩道の交差点側の端から、外へ測った長さ。</summary>
        /// <param name="position">縁石の、車道側の位置。</param>
        public double PlaceOf(Vec2 position)
        {
            (double distance, double left) = _stretch.Locate(position);
            return (distance - _layout.CrosswalkStartAt(left)) * _layout.Sign;
        }

        /// <summary>縁石を下げる割合。</summary>
        public double AmountAt(Vec2 position)
        {
            (double distance, double left) = _stretch.Locate(position);
            double start = _layout.CrosswalkStartAt(left);
            double place = (distance - start) * _layout.Sign;

            // 口より先は道路のメッシュなので、口までに元の高さへ戻す。
            double room = (_mouthDistance - start) * _layout.Sign - _layout.CrosswalkWidth;
            double outer = Math.Max(1e-6, Math.Min(KerbRamp.Length, room));
            double beyond = Math.Max(-place / KerbRamp.Length, (place - _layout.CrosswalkWidth) / outer);
            return Math.Max(0, Math.Min(1, 1 - beyond));
        }
    }
}
