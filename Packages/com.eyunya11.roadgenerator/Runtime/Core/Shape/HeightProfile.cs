using System;
using System.Collections.Generic;
using System.Linq;

namespace RoadGenerator.Core
{
    /// <summary>道路に沿った高さ。一定の勾配を、放物線でつなぐ。</summary>
    public sealed class HeightProfile
    {
        private readonly double[] _distances;
        private readonly double[] _heights;
        private readonly double[] _grades;
        private readonly double[] _halfLengths;

        /// <param name="distances">高さが決まっている所。始点と終点を含む。</param>
        /// <param name="halfLengths">それぞれの所の、放物線の半分の長さ。始点と終点は0。</param>
        internal HeightProfile(double[] distances, double[] heights, double[] grades, double[] halfLengths)
        {
            _distances = distances;
            _heights = heights;
            _grades = grades;
            _halfLengths = halfLengths;
            Points = distances.Select((distance, i) => (distance, heights[i], halfLengths[i])).ToArray();

            var keys = new List<double>();
            for (int i = 0; i < distances.Length; i++)
            {
                if (halfLengths[i] > 0)
                {
                    keys.Add(distances[i] - halfLengths[i]);
                    keys.Add(distances[i] + halfLengths[i]);
                }
            }

            KeyDistances = keys;

            for (int i = 0; i < grades.Length; i++)
            {
                if (i == 0 || Math.Abs(grades[i]) > Math.Abs(SteepestGrade))
                {
                    SteepestGrade = grades[i];
                    SteepestDistance =
                        (distances[i] + halfLengths[i] + distances[i + 1] - halfLengths[i + 1]) / 2;
                }
            }
        }

        /// <summary>いちばん急な勾配。下り坂なら負。</summary>
        public double SteepestGrade { get; }

        public double SteepestDistance { get; }

        /// <summary>放物線の始まりと終わり。</summary>
        public IReadOnlyList<double> KeyDistances { get; }

        /// <summary>勾配が変わる点と両端。高さは、丸める前のもの。</summary>
        internal IReadOnlyList<(double Distance, double Height, double HalfLength)> Points { get; }

        public double HeightAt(double distance)
        {
            double along = Clamp(distance);
            int curve = FindCurve(along);
            if (curve >= 0)
            {
                double x = along - (_distances[curve] - _halfLengths[curve]);
                double change = _grades[curve] - _grades[curve - 1];
                return _heights[curve] - _grades[curve - 1] * _halfLengths[curve]
                    + _grades[curve - 1] * x + change * x * x / (4 * _halfLengths[curve]);
            }

            int leg = FindLeg(along);
            return _heights[leg] + _grades[leg] * (along - _distances[leg]);
        }

        /// <summary>
        /// 一部だけを、丸める前の折れ線にして取り出す。丸みの途中で切れるときは、切れた丸みごとに、同じ形になる折れ点を置く。
        /// </summary>
        /// <returns>両端を含む。距離は、元の始点から測る。</returns>
        internal List<(double Distance, double Height)> Cut(double start, double end)
        {
            const double AtEdge = 1e-6;
            var points = new List<(double Distance, double Height)> { (start, HeightAt(start)) };
            foreach ((double distance, double height, double half) in Points)
            {
                double from = Math.Max(start, distance - half);
                double to = Math.Min(end, distance + half);
                if (distance - half >= start - AtEdge && distance + half <= end + AtEdge)
                {
                    if (distance > start + AtEdge && distance < end - AtEdge)
                    {
                        points.Add((distance, height));
                    }
                }
                else if (to - from > AtEdge)
                {
                    double middle = (from + to) / 2;
                    points.Add((middle, HeightAt(from) + GradeAt(from) * (middle - from)));
                }
            }

            points.Add((end, HeightAt(end)));
            return points;
        }

        /// <summary>点のすぐ隣の、丸みを除いた勾配。</summary>
        /// <param name="isAfter">点の先を見るか。false なら手前を見る。</param>
        internal double GradeBeside(double distance, bool isAfter)
        {
            const double SamePoint = 0.01;
            int leg = isAfter
                ? Array.FindLastIndex(_distances, item => item <= distance + SamePoint)
                : Array.FindIndex(_distances, item => item >= distance - SamePoint) - 1;
            return _grades[Math.Max(0, Math.Min(_grades.Length - 1, leg))];
        }

        public double GradeAt(double distance)
        {
            double along = Clamp(distance);
            int curve = FindCurve(along);
            if (curve >= 0)
            {
                double x = along - (_distances[curve] - _halfLengths[curve]);
                return _grades[curve - 1] + (_grades[curve] - _grades[curve - 1]) * x / (2 * _halfLengths[curve]);
            }

            return _grades[FindLeg(along)];
        }

        private double Clamp(double distance) =>
            Math.Max(0, Math.Min(_distances[_distances.Length - 1], distance));

        private int FindCurve(double distance)
        {
            for (int i = 1; i < _distances.Length - 1; i++)
            {
                if (_halfLengths[i] > 0 && Math.Abs(distance - _distances[i]) <= _halfLengths[i])
                {
                    return i;
                }
            }

            return -1;
        }

        private int FindLeg(double distance)
        {
            int leg = _grades.Length - 1;
            while (leg > 0 && _distances[leg] > distance)
            {
                leg--;
            }

            return leg;
        }
    }
}
