using System.Collections.Generic;

namespace RoadGenerator.Core
{
    /// <summary>路面の「止まれ」の文字。形は、四角を組み合わせて決めたもの。</summary>
    public static class StopText
    {
        private const double LetterWidth = 0.8;

        /// <summary>縦の線の太さの半分（m）。</summary>
        private const double UprightHalf = 0.075;

        /// <summary>横の線の太さの半分（m）。低い所から見ても細く見えないように、縦の線より太くする。</summary>
        private const double LevelHalf = 0.15;

        // 線の両端。文字の枠の左下から測る。
        private static readonly (bool IsUpright, double X1, double Y1, double X2, double Y2)[][] Letters =
        {
            new[]
            {
                (false, 0, 0.15, 0.8, 0.15), (true, 0.46, 0.3, 0.46, 2.4), (true, 0.17, 0.3, 0.17, 1.55),
                (false, 0.535, 1.35, 0.78, 1.35),
            },
            new[]
            {
                (false, 0.04, 2.02, 0.76, 2.02), (false, 0.08, 1.44, 0.72, 1.44), (true, 0.45, 0.2, 0.45, 2.4),
                (false, 0.04, 0.7, 0.45, 0.7), (true, 0.115, 0.3, 0.115, 0.55), (false, 0.04, 0.15, 0.525, 0.15),
                (false, 0.45, 0.5, 0.8, 0.2),
            },
            new[]
            {
                (true, 0.2, 0, 0.2, 2.4), (false, 0, 1.85, 0.3, 1.85), (true, 0.17, 1.3, 0.075, 0.65),
                (true, 0.24, 1.1, 0.43, 1.75), (false, 0.4, 1.8, 0.6, 1.8), (true, 0.555, 1.65, 0.555, 0.3),
                (false, 0.48, 0.15, 0.74, 0.15), (true, 0.725, 0.3, 0.725, 0.8),
            },
        };

        /// <summary>交差点へ向かう車から読める向きに並べる。「止」がいちばん交差点に近い。</summary>
        /// <param name="start">文字の、交差点側の端。道路の始点から測る。</param>
        /// <param name="sign">交差点から離れる向き。終点へ向かうなら1、始点へ向かうなら-1。</param>
        /// <param name="center">文字の真ん中の、中心線から左への位置。</param>
        public static IReadOnlyList<RoadMark> Create(RoadShape shape, double start, int sign, double center)
        {
            var marks = new List<RoadMark>();
            for (int i = 0; i < Letters.Length; i++)
            {
                double bottom = i * (MarkSizes.LetterLength + MarkSizes.LetterGap) + MarkSizes.LetterLength;
                foreach ((bool isUpright, double x1, double y1, double x2, double y2) in Letters[i])
                {
                    double x = isUpright ? UprightHalf : 0;
                    double y = isUpright ? 0 : LevelHalf;
                    marks.Add(isUpright
                        ? new RoadMark(
                            At(x1 - x, y1), At(x1 + x, y1), At(x2 + x, y2), At(x2 - x, y2), SurfaceKind.WhiteLine)
                        : new RoadMark(
                            At(x1, y1 + y), At(x2, y2 + y), At(x2, y2 - y), At(x1, y1 - y), SurfaceKind.WhiteLine));
                }

                Vec2 At(double x, double y) => shape.Plan.PointAt(start + sign * (bottom - y))
                    .Offset(center + sign * (x - LetterWidth / 2));
            }

            return marks;
        }
    }
}
