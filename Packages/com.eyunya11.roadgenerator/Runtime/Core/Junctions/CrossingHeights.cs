using System;
using System.Collections.Generic;
using System.Linq;

namespace RoadGenerator.Core
{
    /// <summary>交差点の所で、道路の高さを、主の道路に合わせる。</summary>
    internal static class CrossingHeights
    {
        /// <summary>元の高さへ戻すときの勾配。道路構造令の、交差点の近くの上限。</summary>
        private const double ReturnGrade = 0.025;

        /// <summary>これより急にしないと届かない角や高さの点は、使わない。</summary>
        private const double SteepestGrade = 0.1;

        private const double SamePoint = 0.01;

        /// <summary>
        /// 主の車道の幅だけ平らな所を作り、その外側で元の高さへ戻す。
        /// 平らな所がないと、縦の丸めで、交わる所の高さがずれる。
        /// </summary>
        /// <param name="points">端、角、高さの点。距離の順。書き換える。</param>
        /// <returns>高さを変えない所。勾配が変わらなくても外さず、丸みもここを越えない。</returns>
        public static ISet<double> AddTo(
            List<(double Distance, double Height)> points, RoadNetwork network, Road road, IRoadTypeSource types,
            PlanCurve plan)
        {
            List<Landing> landings = FindLandings(network, road, types, plan);
            if (landings.Count == 0)
            {
                return new HashSet<double>();
            }

            var line = new HeightLine(points);
            for (int i = 0; i < landings.Count; i++)
            {
                double before = i == 0 ? 0 : landings[i - 1].Distance;
                double after = i == landings.Count - 1 ? plan.Length : landings[i + 1].Distance;
                landings[i].Fit(before, after);
            }

            int last = points.Count - 1;
            List<(double Distance, double Height)> kept = points
                .Where((point, i) => i == 0 || i == last || landings.All(landing => landing.CanReach(point))).ToList();
            points.Clear();
            points.AddRange(kept);
            for (int i = 0; i <= landings.Count; i++)
            {
                AddReturns(
                    points, line, kept, i == 0 ? null : landings[i - 1], i == landings.Count ? null : landings[i]);
            }

            foreach (Landing landing in landings)
            {
                points.Add((landing.Start, landing.Height));
                points.Add((landing.Distance, landing.Height));
                points.Add((landing.End, landing.Height));
            }

            points.Sort((a, b) => a.Distance.CompareTo(b.Distance));
            return new HashSet<double>(landings.Select(landing => landing.Distance));
        }

        private static List<Landing> FindLandings(
            RoadNetwork network, Road road, IRoadTypeSource types, PlanCurve plan)
        {
            var landings = new List<Landing>();
            foreach (RoadCrossing crossing in network.Crossings.Where(c => c.IsJunction && c.IsFinite && c.Uses(road.Id)))
            {
                Road first = network.FindRoad(crossing.FirstRoadId);
                Road second = network.FindRoad(crossing.SecondRoadId);
                if (first == null || second == null)
                {
                    continue;
                }

                bool isFirstMain = MainRoad.IsFirstMain(network, crossing, types);
                if ((isFirstMain ? second : first).Id != road.Id)
                {
                    continue;
                }

                // 編集の途中では、交わりの距離が、まだ道路に合っていないことがある。
                double distance = isFirstMain ? crossing.SecondDistance : crossing.FirstDistance;
                Road main = isFirstMain ? first : second;
                PlanCurve mainPlan = main == road ? plan : RoadShapeBuilder.BuildPlan(network, main, types);
                if (mainPlan == null || distance <= SamePoint || distance >= plan.Length - SamePoint
                    || landings.Any(landing => Math.Abs(landing.Distance - distance) <= SamePoint))
                {
                    continue;
                }

                Vec2 mainDirection = mainPlan.PointAt(
                    isFirstMain ? crossing.FirstDistance : crossing.SecondDistance).Direction;
                double sin = Math.Abs(Vec2.Cross(mainDirection, plan.PointAt(distance).Direction));
                double half = MainRoad.WidthOf(StandardRoadTypes.OrMissing(types.Find(main.TypeId))) / 2;
                landings.Add(new Landing(distance, crossing.Position.Y, half / Math.Max(sin, 0.1)));
            }

            return landings.OrderBy(landing => landing.Distance).ToList();
        }

        /// <summary>続く2つの平らな所の間に、元の高さへ戻る点を足す。</summary>
        /// <param name="left">始点の側なら null。</param>
        /// <param name="right">終点の側なら null。</param>
        private static void AddReturns(
            List<(double Distance, double Height)> points, HeightLine line,
            IReadOnlyList<(double Distance, double Height)> kept, Landing left, Landing right)
        {
            double start = left?.End ?? kept[0].Distance;
            double end = right?.Start ?? kept[kept.Count - 1].Distance;
            double[] between = kept.Select(point => point.Distance).Where(d => d >= start && d <= end).ToArray();
            double leaving = left == null ? start : start + LengthFrom(left, start);
            double arriving = right == null ? end : end - LengthFrom(right, end);
            if (between.Length == 0 && leaving > arriving - SamePoint)
            {
                // 元の高さまで戻る前に次の交差点が来るので、まっすぐ結ぶ。
                return;
            }

            if (left != null && leaving < (between.Length > 0 ? between[0] : end) - SamePoint)
            {
                points.Add((leaving, line.At(leaving)));
            }

            if (right != null && arriving > (between.Length > 0 ? between[between.Length - 1] : start) + SamePoint)
            {
                points.Add((arriving, line.At(arriving)));
            }

            double LengthFrom(Landing landing, double edge) =>
                Math.Max(SamePoint, Math.Abs(line.At(edge) - landing.Height) / ReturnGrade);
        }

        /// <summary>交わる所の、平らな部分。</summary>
        private sealed class Landing
        {
            private readonly double _half;

            public Landing(double distance, double height, double half)
            {
                Distance = distance;
                Height = height;
                _half = half;
            }

            public double Distance { get; }

            public double Height { get; }

            public double Start { get; private set; }

            public double End { get; private set; }

            /// <summary>端や隣の交差点までの、3分の1より広げない。</summary>
            public void Fit(double before, double after)
            {
                Start = Distance - Math.Min(_half, (Distance - before) / 3);
                End = Distance + Math.Min(_half, (after - Distance) / 3);
            }

            /// <summary>平らな所の外にあり、急すぎない坂で届く点か。</summary>
            public bool CanReach((double Distance, double Height) point)
            {
                double gap = Math.Max(Start - point.Distance, point.Distance - End);
                return gap > SamePoint && gap * SteepestGrade >= Math.Abs(point.Height - Height);
            }
        }
    }
}
