using System;
using System.Collections.Generic;
using System.Linq;

namespace RoadGenerator.Core
{
    /// <summary>道路に沿って近い信号を探す。</summary>
    public static class SignalNeighbors
    {
        /// <summary>これより近い信号は、一緒に青にする（m）。</summary>
        private const double Near = 150;

        private const uint OffsetPurpose = 2;

        /// <summary>
        /// 信号の動きを遅らせる秒数。同じ道路が主で、秒数も同じ近い信号には、同じ値を返す。
        /// </summary>
        /// <returns>0以上、1周未満の整数。信号でなければ0。</returns>
        public static double OffsetOf(RoadIndex index, Junction junction)
        {
            SignalPlan plan = SignalPlan.Create(junction);
            if (plan == null)
            {
                return 0;
            }

            // 次々につながる信号を、すべて1つの組にする。
            double end = SignalDay.EndHourOf(junction.Outline.Equipment.Signal);
            var group = new HashSet<int> { junction.Id };
            var remaining = new Queue<Junction>();
            remaining.Enqueue(junction);
            while (remaining.Count > 0)
            {
                foreach ((Junction other, _) in FindNear(index, remaining.Dequeue(), true))
                {
                    if (!group.Contains(other.Id)
                        && SignalDay.EndHourOf(other.Outline.Equipment.Signal) == end
                        && SignalPlan.Create(other)?.HasSameTiming(plan) == true)
                    {
                        group.Add(other.Id);
                        remaining.Enqueue(other);
                    }
                }
            }

            return Scrambler.Choose(group.Min(), OffsetPurpose, (int)Math.Ceiling(plan.Cycle));
        }

        /// <summary>いちばん近い隣の信号までの、道路に沿った長さ（m）。押しボタン式の横断歩道も数える。</summary>
        /// <returns>150 mより近い信号がなければ null。</returns>
        public static double? NearestWithin150(RoadIndex index, Junction junction)
        {
            IEnumerable<double> signals = FindNear(index, junction, false).Select(item => item.Length);
            IEnumerable<double> buttons =
                from mouth in junction.Outline.Mouths
                from crosswalk in index.Network.Crosswalks
                where crosswalk.HasButton && crosswalk.RoadId == mouth.Road.Id
                let length = mouth.Outward(crosswalk.Distance)
                where length > 0
                select length;
            return signals.Concat(buttons).Where(length => length < Near).OrderBy(length => length)
                .Select(length => (double?)length).FirstOrDefault();
        }

        /// <summary>道路に沿って近い、信号のある交差点。</summary>
        /// <param name="isMainOnly">どちらの交差点でも主の道路だけを調べるか。</param>
        private static IEnumerable<(Junction Junction, double Length)> FindNear(
            RoadIndex index, Junction junction, bool isMainOnly) =>
            from mouth in junction.Outline.Mouths
            where !isMainOnly || IsMain(junction, mouth)
            from other in index.JunctionsOf(mouth.Road.Id)
            where other.Id != junction.Id && other.Control == JunctionControl.Signal
            from facing in other.Outline.Mouths
            where facing.Road.Id == mouth.Road.Id && facing.Sign == -mouth.Sign
                && (!isMainOnly || IsMain(other, facing))
            let length = mouth.Outward(facing.Distance)
            where length > 0 && length <= Near
            select (other, length);

        private static bool IsMain(Junction junction, JunctionArm mouth) =>
            mouth == junction.Outline.Main?.First || mouth == junction.Outline.Main?.Second;
    }
}
