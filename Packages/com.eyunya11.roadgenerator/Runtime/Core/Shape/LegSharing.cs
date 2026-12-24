using System;
using System.Collections.Generic;

namespace RoadGenerator.Core
{
    /// <summary>隣り合う角どうしで、間の区間の長さを分け合う。</summary>
    internal static class LegSharing
    {
        /// <summary>これより短い余りは、分けない。</summary>
        private const double SmallestRest = 1e-9;

        /// <param name="legs">区間の長さ。角より1つ多い。</param>
        public static void Allocate(IReadOnlyList<double> legs, IReadOnlyList<LegDemand> demands)
        {
            int count = demands.Count;
            var before = new double[count];
            var after = new double[count];
            for (int leg = 0; leg < legs.Count; leg++)
            {
                bool hasLeft = leg > 0;
                bool hasRight = leg < count;
                double left = legs[leg];
                double right = legs[leg];
                if (hasLeft && hasRight)
                {
                    (left, right) = Split(legs[leg], demands[leg - 1].WantedAfter, demands[leg].WantedBefore);
                }

                if (hasLeft)
                {
                    after[leg - 1] = left;
                }

                if (hasRight)
                {
                    before[leg] = right;
                }
            }

            for (int i = 0; i < count; i++)
            {
                demands[i].Give(before[i], after[i]);
            }

            ShareRest(legs, demands);
        }

        /// <summary>
        /// 隣が使い残した分も使う。伸ばせる角を、どれも同じ長さずつ、伸ばせなくなるまで伸ばす。
        /// 端から順に配ると、道路の始点と終点を入れ替えただけで形が変わってしまう。
        /// </summary>
        private static void ShareRest(IReadOnlyList<double> legs, IReadOnlyList<LegDemand> demands)
        {
            int count = demands.Count;
            var growsBefore = new bool[count];
            var growsAfter = new bool[count];
            for (int i = 0; i < count; i++)
            {
                growsBefore[i] = demands[i].WantsBefore;
                growsAfter[i] = demands[i].WantsAfter;
            }

            while (true)
            {
                for (int i = 0; i < count; i++)
                {
                    growsBefore[i] &= demands[i].WantsBefore && RestOf(i) > SmallestRest;
                    growsAfter[i] &= demands[i].WantsAfter && RestOf(i + 1) > SmallestRest;
                    if (demands[i].IsSymmetric)
                    {
                        growsBefore[i] = growsAfter[i] = growsBefore[i] && growsAfter[i];
                    }
                }

                double step = double.PositiveInfinity;
                for (int leg = 0; leg < legs.Count; leg++)
                {
                    int users = (leg > 0 && growsAfter[leg - 1] ? 1 : 0) + (leg < count && growsBefore[leg] ? 1 : 0);
                    step = users > 0 ? Math.Min(step, RestOf(leg) / users) : step;
                }

                if (double.IsPositiveInfinity(step))
                {
                    return;
                }

                // 欲しい長さまでの残りが少ない角があれば、そこで一度止め、余りを配り直す。
                for (int i = 0; i < count; i++)
                {
                    step = growsBefore[i] ? Math.Min(step, demands[i].WantedBefore - demands[i].Before) : step;
                    step = growsAfter[i] ? Math.Min(step, demands[i].WantedAfter - demands[i].After) : step;
                }

                for (int i = 0; i < count; i++)
                {
                    demands[i].Give(
                        demands[i].Before + (growsBefore[i] ? step : 0), demands[i].After + (growsAfter[i] ? step : 0));
                }
            }

            double RestOf(int leg) =>
                legs[leg] - (leg > 0 ? demands[leg - 1].After : 0) - (leg < count ? demands[leg].Before : 0);
        }

        /// <summary>隣の角が使っていない、前の区間の長さ。</summary>
        public static double RoomBefore(IReadOnlyList<double> legs, IReadOnlyList<LegDemand> demands, int index) =>
            Math.Max(0, legs[index] - (index > 0 ? demands[index - 1].After : 0));

        /// <summary>隣の角が使っていない、後の区間の長さ。</summary>
        public static double RoomAfter(IReadOnlyList<double> legs, IReadOnlyList<LegDemand> demands, int index) =>
            Math.Max(0, legs[index + 1] - (index + 1 < demands.Count ? demands[index + 1].Before : 0));

        private static (double Left, double Right) Split(double leg, double left, double right)
        {
            double half = leg / 2;
            if (left + right <= leg)
            {
                return (left, right);
            }

            bool leftIsGreedy = double.IsPositiveInfinity(left);
            bool rightIsGreedy = double.IsPositiveInfinity(right);
            if (leftIsGreedy && rightIsGreedy)
            {
                return (half, half);
            }

            if (leftIsGreedy)
            {
                double rest = Math.Max(leg - right, leg / 4);
                return (rest, leg - rest);
            }

            if (rightIsGreedy)
            {
                double rest = Math.Max(leg - left, leg / 4);
                return (leg - rest, rest);
            }

            if (left <= half)
            {
                return (left, leg - left);
            }

            return right <= half ? (leg - right, right) : (half, half);
        }
    }
}
