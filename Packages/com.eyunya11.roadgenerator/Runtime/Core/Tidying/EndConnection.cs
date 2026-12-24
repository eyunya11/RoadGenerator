using System;
using System.Collections.Generic;
using System.Linq;

namespace RoadGenerator.Core
{
    /// <summary>2つの端を、どちらの向きにも滑らかに続くようにつなぐ角を求める。</summary>
    internal static class EndConnection
    {
        private const double SamePoint = 0.01;
        private const double SameDirection = 1e-9;
        // 180度に近づくほど、角が遠くへ飛び出し、細長い輪になる。
        private const double SharpestTurn = 170 * Math.PI / 180;

        /// <summary>角を増やすのは、半径がこの割合より大きくなるときだけ。</summary>
        private const double WorthTwoCorners = 1.01;

        /// <param name="out1">1つ目の端から先へ延ばす向き。長さは1。</param>
        /// <param name="out2">2つ目の端から先へ延ばす向き。</param>
        /// <param name="wantedRadius">これより大きければ、角は1つでよい。</param>
        /// <returns>ほぼ真後ろへ折り返さないとつなげなければ false。</returns>
        public static bool TryFind(
            Vec3 start, Vec2 out1, Vec3 end, Vec2 out2, double wantedRadius, out List<RoadCorner> corners)
        {
            Vec2 gap = end.Plan - start.Plan;
            bool isFacing = Vec2.Dot(out1, gap) > 0 && Vec2.Dot(out2, gap) < 0;
            corners = new List<RoadCorner>();
            if (isFacing && Math.Abs(Vec2.Cross(out1, gap)) <= SamePoint
                && Math.Abs(Vec2.Cross(out2, gap)) <= SamePoint)
            {
                return true;
            }

            Bend[] one = OneCorner(start.Plan, out1, end.Plan, out2);
            Bend[] two = TwoCorners(start.Plan, out1, end.Plan, out2);
            double oneRadius = SmallestRadius(one);
            double twoRadius = SmallestRadius(two);
            Bend[] chosen = oneRadius >= wantedRadius || oneRadius * WorthTwoCorners >= twoRadius ? one : two;
            if (SmallestRadius(chosen) <= 0)
            {
                return false;
            }

            // 高さは、カーブに沿った長さに比例させる。
            double length = LengthTo(chosen, chosen.Length, start.Plan, end.Plan);
            for (int i = 0; i < chosen.Length; i++)
            {
                double share = LengthTo(chosen, i, start.Plan, end.Plan) / length;
                corners.Add(new RoadCorner
                {
                    Position = new Vec3(chosen[i].Position, start.Y + (end.Y - start.Y) * share),
                });
            }

            return true;
        }

        /// <summary>延長線が、どちらも前で交わる所。</summary>
        private static Bend[] OneCorner(Vec2 start, Vec2 out1, Vec2 end, Vec2 out2)
        {
            double cross = Vec2.Cross(out1, out2);
            if (Math.Abs(cross) < SameDirection)
            {
                return null;
            }

            double first = Vec2.Cross(end - start, out2) / cross;
            double second = Vec2.Cross(end - start, out1) / cross;
            return first > SamePoint && second > SamePoint
                ? new[] { new Bend(start + out1 * first, out1, out2 * -1, Math.Min(first, second)) }
                : null;
        }

        /// <summary>端から角までを、2つの角の間の半分と同じ長さにする。どちらのカーブも、長さを余さず使える。</summary>
        private static Bend[] TwoCorners(Vec2 start, Vec2 out1, Vec2 end, Vec2 out2)
        {
            // |end - start + (out2 - out1) u| = 2u を解く。
            Vec2 gap = end - start;
            Vec2 change = out2 - out1;
            double a = Vec2.Dot(change, change) - 4;
            double b = 2 * Vec2.Dot(gap, change);
            double c = Vec2.Dot(gap, gap);
            double tangent = Math.Abs(a) < SameDirection ? -c / b : (-b - Math.Sqrt(b * b - 4 * a * c)) / (2 * a);
            if (!Vec3.IsNumber(tangent) || tangent <= SamePoint)
            {
                return null;
            }

            Vec2 first = start + out1 * tangent;
            Vec2 second = end + out2 * tangent;
            Vec2 between = (second - first).Normalized();
            return new[]
            {
                new Bend(first, out1, between, tangent), new Bend(second, between, out2 * -1, tangent),
            };
        }

        private static double SmallestRadius(Bend[] bends) =>
            bends == null || bends.Any(bend => bend.Turn > SharpestTurn) ? 0 : bends.Min(bend => bend.Radius);

        /// <summary>始点から、カーブに沿って <paramref name="index"/> 番目の角の真ん中までの長さ。</summary>
        private static double LengthTo(Bend[] bends, int index, Vec2 start, Vec2 end)
        {
            double length = 0;
            Vec2 previous = start;
            for (int i = 0; i <= index; i++)
            {
                length += ((i < bends.Length ? bends[i].Position : end) - previous).Length;
                if (i < bends.Length)
                {
                    // 角の点を通る代わりに、円弧を通る。
                    length -= bends[i].Saving * (i < index ? 2 : 1);
                    previous = bends[i].Position;
                }
            }

            return length;
        }

        /// <summary>円弧で曲がる角。</summary>
        private sealed class Bend
        {
            public Bend(Vec2 position, Vec2 from, Vec2 to, double tangent)
            {
                Position = position;
                Turn = Math.Abs(Math.Atan2(Vec2.Cross(from, to), Vec2.Dot(from, to)));
                Radius = tangent / Math.Tan(Turn / 2);
                Saving = Turn > SameDirection ? tangent - Radius * Turn / 2 : 0;
            }

            public Vec2 Position { get; }

            public double Turn { get; }

            public double Radius { get; }

            /// <summary>円弧の半分が、角の点を通るより短い長さ。</summary>
            public double Saving { get; }
        }
    }
}
