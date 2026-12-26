using System;
using System.Collections.Generic;
using System.Linq;

namespace RoadGenerator.Core
{
    /// <summary>口を、同じときに青にする組に分け、秒数を決める。</summary>
    internal static class SignalPlanner
    {
        /// <summary>違う道路の端でも、一直線からこの角度までなら、向かい合うとみなす。</summary>
        private const double Facing = 30 * Math.PI / 180;

        public static SignalPlan Create(Junction junction)
        {
            if (junction.Control != JunctionControl.Signal)
            {
                return null;
            }

            IReadOnlyList<JunctionArm> arms = junction.Outline.Mouths;
            List<int[]> groups = GroupMouths(junction.Outline);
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

        /// <summary>主の2つの口を最初に、残りは主の1つ目から時計回りに見つけた順に組にする。</summary>
        internal static List<int[]> GroupMouths(JunctionOutline outline)
        {
            IReadOnlyList<JunctionArm> arms = outline.Mouths;
            int first = IndexOf(outline.Main.Value.First);
            int second = IndexOf(outline.Main.Value.Second);
            var groups = new List<int[]> { new[] { first, second } };
            List<int> rest = Enumerable.Range(1, arms.Count - 1).Select(step => (first + step) % arms.Count)
                .Where(mouth => mouth != second).ToList();
            while (rest.Count > 0)
            {
                int mouth = rest[0];
                rest.RemoveAt(0);
                int partner = rest.Where(other => IsThrough(arms[mouth], arms[other])).DefaultIfEmpty(-1).First();
                if (partner < 0)
                {
                    partner = rest.Where(other => OffStraight(arms[mouth], arms[other]) <= Facing
                            && !rest.Any(third => IsThrough(arms[other], arms[third])))
                        .OrderBy(other => OffStraight(arms[mouth], arms[other])).DefaultIfEmpty(-1).First();
                }

                rest.Remove(partner);
                groups.Add(partner < 0 ? new[] { mouth } : new[] { mouth, partner });
            }

            return groups;

            int IndexOf(JunctionArm arm) => Enumerable.Range(0, arms.Count).First(i => arms[i] == arm);

            // 交差点の中で続いている、1本の道路の両側か。輪になった道路の両端は、続いていない。
            bool IsThrough(JunctionArm a, JunctionArm b)
            {
                if (a.Road != b.Road || a.Sign == b.Sign)
                {
                    return false;
                }

                (JunctionArm before, JunctionArm after) = a.Sign < 0 ? (a, b) : (b, a);
                return before.Distance <= after.Distance && !arms.Any(arm =>
                    arm.Road == a.Road && arm != a && arm != b
                    && arm.Distance >= before.Distance && arm.Distance <= after.Distance);
            }
        }

        /// <summary>2つの口が、一直線からどれだけ曲がっているか。</summary>
        internal static double OffStraight(JunctionArm a, JunctionArm b) =>
            Math.Abs(Math.PI - JunctionOutline.GapTo(a, b));

        /// <summary>道路の向きと、口の横断歩道を渡る向きの間の角度。0から90度。</summary>
        private static double AngleToCrosswalk(JunctionArm road, JunctionArm mouth) =>
            Math.Abs(Math.Asin(Math.Max(-1, Math.Min(1, Math.Cos(road.Angle - mouth.Angle)))));
    }
}
