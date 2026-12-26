using System;
using System.Collections.Generic;
using System.Linq;

namespace RoadGenerator.Core
{
    /// <summary>口を、同じときに青にする組に分け、秒数を決める。</summary>
    internal static class SignalPlanner
    {
        public static SignalPlan Create(Junction junction)
        {
            if (junction.Control != JunctionControl.Signal)
            {
                return null;
            }

            IReadOnlyList<JunctionArm> arms = junction.Outline.Mouths;
            List<int[]> groups = MouthGroups.Find(junction.Outline);
            bool[] hasCars = groups.Select(group => group.Any(HasEntry)).ToArray();

            // 横断歩道の番。一緒に青にできる車の番がなければ -1。
            int[] walkGroups = arms.Select((arm, mouth) => HasCrosswalk(mouth)
                ? Enumerable.Range(0, groups.Count).Where(i => hasCars[i] && !groups[i].Contains(mouth))
                    .OrderBy(i => Math.Round(groups[i].Min(other => AngleToCrosswalk(arms[other], arm)), 6))
                    .DefaultIfEmpty(-1).First()
                : -1).ToArray();

            SignalEdit edit = junction.Outline.Equipment.Signal;
            var phases = new List<SignalPhase>();
            for (int i = 0; i < groups.Count; i++)
            {
                if (hasCars[i])
                {
                    double green = i == 0
                        ? SignalTiming.Choose(edit.MainGreen, SignalTiming.MainGreen)
                        : SignalTiming.Choose(edit.OtherGreen, SignalTiming.OtherGreen);
                    phases.Add(CreatePhase(groups[i].Where(HasEntry), CrosswalksOf(i), i == 0, green));
                }
            }

            int[] walkOnly = CrosswalksOf(-1);
            if (walkOnly.Length > 0)
            {
                phases.Add(CreatePhase(Enumerable.Empty<int>(), walkOnly, false, 0));
            }

            return phases.Count == 0 ? null : new SignalPlan(
                phases, SignalTiming.Choose(edit.Yellow, SignalTiming.Yellow),
                SignalTiming.Choose(edit.AllRed, SignalTiming.AllRed));

            bool HasEntry(int mouth) => junction.Mouths[mouth].Layout.EntryLanes.Count > 0;

            bool HasCrosswalk(int mouth) => junction.Mouths[mouth].Layout.Equipment.HasCrosswalk;

            int[] CrosswalksOf(int group) => Enumerable.Range(0, arms.Count)
                .Where(mouth => HasCrosswalk(mouth) && walkGroups[mouth] == group).ToArray();

            SignalPhase CreatePhase(IEnumerable<int> cars, int[] crosswalks, bool isMain, double green) =>
                new SignalPhase(
                    cars.ToArray(), crosswalks, isMain,
                    crosswalks.Select(mouth => 2 * arms[mouth].Road.Half).DefaultIfEmpty(0).Max(), green);
        }

        /// <summary>道路の向きと、口の横断歩道を渡る向きの間の角度。0から90度。</summary>
        private static double AngleToCrosswalk(JunctionArm road, JunctionArm mouth) =>
            Math.Abs(Math.Asin(Math.Max(-1, Math.Min(1, Math.Cos(road.Angle - mouth.Angle)))));
    }
}
