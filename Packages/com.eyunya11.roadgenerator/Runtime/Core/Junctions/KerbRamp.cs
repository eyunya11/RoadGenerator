using System;
using System.Linq;

namespace RoadGenerator.Core
{
    /// <summary>横断歩道の前で、縁石を下げる。</summary>
    internal static class KerbRamp
    {
        /// <summary>元の高さに戻すまでの長さ（m）。</summary>
        public const double Length = 1;

        /// <summary>下げた縁石の、車道からの高さ（m）。</summary>
        private const double Step = 0.02;

        private const double Tolerance = 1e-9;

        /// <summary>縁石の車道側をほぼ車道の高さまで、歩道側を歩道の高さまで下げる。</summary>
        /// <param name="amount">下げる割合。0で元のまま、1で下げきる。</param>
        /// <param name="half">これより中央に近い縁石は、中央分離帯のものなので下げない。</param>
        public static StripProfile Lower(StripProfile profile, double amount, double half = 0)
        {
            if (profile == null || amount <= 0)
            {
                return profile;
            }

            SectionStrip[] strips = profile.Strips.ToArray();
            for (int i = 0; i < profile.Strips.Count; i++)
            {
                SectionStrip top = profile.Strips[i];
                if (top.Surface != SurfaceKind.Kerb || top.LeftOffset - top.RightOffset <= Tolerance)
                {
                    continue;
                }

                if (top.RightOffset >= half - Tolerance && i > 0 && i + 1 < strips.Length)
                {
                    LowerTo(top.RightOffset, top.RightHeight, profile.Strips[i + 1].RightHeight + Step);
                    LowerTo(top.LeftOffset, top.LeftHeight, profile.Strips[i - 1].LeftHeight);
                }
                else if (top.LeftOffset <= -half + Tolerance && i > 0 && i + 1 < strips.Length)
                {
                    LowerTo(top.LeftOffset, top.LeftHeight, profile.Strips[i - 1].LeftHeight + Step);
                    LowerTo(top.RightOffset, top.RightHeight, profile.Strips[i + 1].RightHeight);
                }
            }

            return new StripProfile(strips, profile.LeftBottom, profile.RightBottom);

            // 同じ点を使う隣の面も、いっしょに下げる。
            void LowerTo(double offset, double height, double target)
            {
                double lowered = height + Math.Min(0, target - height) * amount;
                for (int i = 0; i < strips.Length; i++)
                {
                    SectionStrip strip = strips[i];
                    strips[i] = new SectionStrip(
                        strip.Surface, strip.IsDashed, strip.LeftOffset, Move(strip.LeftOffset, strip.LeftHeight),
                        strip.RightOffset, Move(strip.RightOffset, strip.RightHeight));
                }

                double Move(double at, double old) =>
                    Math.Abs(at - offset) <= Tolerance && Math.Abs(old - height) <= Tolerance ? lowered : old;
            }
        }
    }
}
