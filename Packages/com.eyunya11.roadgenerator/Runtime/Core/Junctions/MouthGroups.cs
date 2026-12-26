using System;
using System.Collections.Generic;
using System.Linq;

namespace RoadGenerator.Core
{
    /// <summary>口の番号を、同じ道路か、向かい合う道路の組に分ける。</summary>
    internal static class MouthGroups
    {
        /// <summary>違う道路の端でも、一直線からこの角度までなら、向かい合うとみなす。</summary>
        private const double Facing = 30 * Math.PI / 180;

        /// <summary>2本の枝道が、同じ向きに並んでいるとみなす角度。</summary>
        private const double SameAngle = 20 * Math.PI / 180;

        /// <summary>主の2つの口を最初に、残りは主の1つ目から時計回りに見つけた順に組にする。</summary>
        public static List<int[]> Find(JunctionOutline outline)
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
                int partner = rest.Where(other => IsThrough(arms, arms[mouth], arms[other])).DefaultIfEmpty(-1).First();
                if (partner < 0)
                {
                    partner = rest.Where(other => OffStraight(arms[mouth], arms[other]) <= Facing
                            && !rest.Any(third => IsThrough(arms, arms[other], arms[third])))
                        .OrderBy(other => OffStraight(arms[mouth], arms[other])).DefaultIfEmpty(-1).First();
                }

                rest.Remove(partner);
                groups.Add(partner < 0 ? new[] { mouth } : new[] { mouth, partner });
            }

            return groups;

            int IndexOf(JunctionArm arm) => Enumerable.Range(0, arms.Count).First(i => arms[i] == arm);
        }

        /// <summary>
        /// 交差点の中で続いている、1本の道路の両側か。輪になった道路の両端は、続いていない。
        /// </summary>
        public static bool IsThrough(IEnumerable<JunctionArm> mouths, JunctionArm a, JunctionArm b)
        {
            if (a.Road != b.Road || a.Sign == b.Sign)
            {
                return false;
            }

            (JunctionArm before, JunctionArm after) = a.Sign < 0 ? (a, b) : (b, a);
            return before.Distance <= after.Distance && !mouths.Any(mouth =>
                mouth.Road == a.Road && mouth != a && mouth != b
                && mouth.Distance >= before.Distance && mouth.Distance <= after.Distance);
        }

        /// <summary>1つ目の口から入ると、2つ目の口が左にあるか。</summary>
        public static bool IsOnLeft(JunctionArm from, JunctionArm to)
        {
            double off = OffStraight(from, to);
            if (Math.PI - off > SameAngle)
            {
                return JunctionOutline.GapTo(from, to) < Math.PI;
            }

            // 同じ向きに並ぶ枝道どうし。向きでは決まらないので、位置で決める。
            var entering = new Vec2(-Math.Sin(from.Angle), -Math.Cos(from.Angle));
            Vec2 apart = to.Road.Shape.PointAt(to.Distance).Position.Plan
                - from.Road.Shape.PointAt(from.Distance).Position.Plan;
            return Vec2.Cross(entering, apart) > 0;
        }

        /// <summary>2つの口が、一直線からどれだけ曲がっているか。</summary>
        public static double OffStraight(JunctionArm a, JunctionArm b) =>
            Math.Abs(Math.PI - JunctionOutline.GapTo(a, b));
    }
}
