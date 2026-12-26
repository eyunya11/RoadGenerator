using System;
using System.Collections.Generic;
using System.Linq;

namespace RoadGenerator.Core
{
    /// <summary>1つにまとまった場所から、車道の外周と口を求める。</summary>
    internal sealed class JunctionOutline
    {
        private const double FullTurn = 2 * Math.PI;
        private const double StraightGap = 165 * Math.PI / 180;
        private const double OpenGap = 195 * Math.PI / 180;

        /// <summary>縁の交点を探すとき、場所を越えて延ばす長さ（m）。</summary>
        private const double Overshoot = 15;

        /// <summary>口を、場所から離す長さ（m）。</summary>
        private const double ShortestMouth = 0.5;

        private const double ShortestJoin = 3;
        private const double JoinPerWidth = 1.5;
        private const int MostSteps = 400;

        private readonly List<JunctionArm> _arms;

        private JunctionOutline(IEnumerable<JunctionArm> arms)
        {
            _arms = arms.ToList();
            Places = _arms.Select(arm => arm.Pass.Place).Distinct().ToArray();
        }

        public IReadOnlyList<JunctionPlace> Places { get; }

        /// <summary>口ごとの外周。同じ番号の口から始まる。</summary>
        public IReadOnlyList<JunctionSide> Sides { get; private set; }

        /// <summary>外へ出る道路。時計回り。</summary>
        public IReadOnlyList<JunctionArm> Mouths { get; private set; }

        /// <summary>主の道路の、2つの口。通り抜ける道路がなければ null。</summary>
        public (JunctionArm First, JunctionArm Second)? Main { get; private set; }

        /// <summary>交差点の種類と、口ごとの設備。</summary>
        public MouthPlanner Equipment { get; private set; }

        private Dictionary<JunctionArm, double> Distances { get; } = new Dictionary<JunctionArm, double>();

        /// <summary>口の位置の、道路に沿った距離。</summary>
        public double MouthDistance(JunctionArm mouth) => Distances[mouth];

        /// <param name="edits">手で変えた設備。</param>
        public static JunctionOutline Find(IEnumerable<JunctionArm> arms, IReadOnlyList<JunctionEdit> edits)
        {
            var outline = new JunctionOutline(arms);
            while (true)
            {
                List<JunctionSide> sides = outline.WalkAll();
                if (sides == null)
                {
                    return null;
                }

                JunctionArm stub = FindStub(sides);
                if (stub == null)
                {
                    outline.Finish(sides, edits);
                    return outline;
                }

                outline._arms.Remove(stub);
            }
        }

        private void Finish(List<JunctionSide> sides, IReadOnlyList<JunctionEdit> edits)
        {
            Sides = sides;
            Mouths = sides.Select(side => side.Start).ToArray();
            foreach (JunctionSide side in sides)
            {
                SizeBends(side);
                ShrinkBends(side);
            }

            Main = FindMain();
            var corners = new Dictionary<JunctionArm, double>();
            foreach (JunctionArm mouth in Mouths)
            {
                JunctionSide leaving = sides.Single(side => side.Start == mouth);
                JunctionSide arriving = sides.Single(side => side.End == mouth);
                double reach = ShortestMouth;
                if (leaving.Bends.Count > 0)
                {
                    reach = Math.Max(reach, mouth.Outward(leaving.Pieces[0].End) + leaving.Bends[0].Before);
                }

                if (arriving.Bends.Count > 0)
                {
                    JunctionEdgePiece last = arriving.Pieces[arriving.Pieces.Count - 1];
                    reach = Math.Max(
                        reach, mouth.Outward(last.Start) + arriving.Bends[arriving.Bends.Count - 1].After);
                }

                corners[mouth] = reach;
            }

            Equipment = new MouthPlanner(this, corners, edits);
            foreach (JunctionArm mouth in Mouths)
            {
                double reach = Math.Max(corners[mouth], Equipment.ReachOf(mouth));
                Distances[mouth] = mouth.Distance + mouth.Sign * (mouth.IsRoadEnd ? Math.Min(reach, mouth.Room) : reach);
            }

            foreach (JunctionSide side in sides)
            {
                Trim(side);
            }
        }

        /// <summary>すべての口から外周をたどり、時計回りの順に並べる。</summary>
        private List<JunctionSide> WalkAll()
        {
            JunctionArm[] mouths = _arms.Where(arm => arm.IsMouth)
                .OrderBy(arm => (arm.Angle + FullTurn) % FullTurn).ThenBy(arm => arm.Road.Id).ToArray();
            if (mouths.Length < 2)
            {
                return null;
            }

            var sides = new List<JunctionSide>();
            JunctionArm mouth = mouths[0];
            do
            {
                JunctionSide side = Walk(mouth);
                if (side == null || sides.Count == mouths.Length)
                {
                    return null;
                }

                sides.Add(side);
                mouth = side.End;
            }
            while (mouth != mouths[0]);

            return sides.Count == mouths.Length ? sides : null;
        }

        /// <summary>口から左の縁に沿って内へ進み、場所に着くたびに、時計回りで次の道路へ移る。</summary>
        private JunctionSide Walk(JunctionArm mouth)
        {
            var side = new JunctionSide(mouth);
            var piece = new JunctionEdgePiece(mouth.Road, -mouth.Sign, mouth.Limit, mouth.Distance)
            {
                NearStart = mouth.NearLimit,
            };
            JunctionArm arm = mouth;
            for (int step = 0; step < MostSteps; step++)
            {
                (JunctionArm next, double gap) = FindNext(arm);
                if (next == null)
                {
                    return null;
                }

                if (next.Pass == arm.Pass)
                {
                    piece.End = next.Limit;
                    piece.NearEnd = next.NearLimit;
                }
                else
                {
                    side.Pieces.Add(piece);
                    var following = new JunctionEdgePiece(next.Road, next.Sign, next.Distance, next.Limit)
                    {
                        NearEnd = next.NearLimit,
                    };
                    bool isCorner = false;
                    if (gap < StraightGap && TryMeet(piece, following, out double end, out double start))
                    {
                        piece.End = end;
                        following.Start = start;
                        isCorner = true;
                    }

                    side.Bends.Add(new JunctionBend(gap, isCorner));
                    piece = following;
                }

                if (next.IsMouth)
                {
                    side.Pieces.Add(piece);
                    side.End = next;
                    SkipShortPieces(side);
                    return side;
                }

                arm = _arms.Find(other => other.Pass == next.Target && other.Sign == -next.Sign);
                if (arm == null)
                {
                    return null;
                }
            }

            return null;
        }

        /// <summary>同じ場所から出る道路のうち、時計回りで次のもの。</summary>
        private (JunctionArm Arm, double Gap) FindNext(JunctionArm arm) =>
            _arms.Where(other => other != arm && other.Pass.Place == arm.Pass.Place)
                .Select(other => (other, gap: GapTo(arm, other)))
                .OrderBy(item => item.gap).ThenBy(item => item.other.Road.Id).FirstOrDefault();

        internal static double GapTo(JunctionArm from, JunctionArm to)
        {
            double gap = (to.Angle - from.Angle) % FullTurn;
            return gap > 0 ? gap : gap + FullTurn;
        }

        /// <summary>
        /// 2本の縁の交点のうち、1本目の始まりにいちばん近いもの。隣の場所までになければ、その先も探す。
        /// </summary>
        private static bool TryMeet(
            JunctionEdgePiece first, JunctionEdgePiece second, out double firstDistance, out double secondDistance) =>
            TryMeet(first, first.NearStart, second, second.NearEnd, out firstDistance, out secondDistance)
            || TryMeet(first, first.Start, second, second.End, out firstDistance, out secondDistance);

        private static bool TryMeet(
            JunctionEdgePiece first, double from, JunctionEdgePiece second, double to,
            out double firstDistance, out double secondDistance)
        {
            List<double> along = first.Road.Between(from, first.End + first.Side * Overshoot);
            List<double> across = second.Road.Between(second.Start - second.Side * Overshoot, to);
            Vec2[] firstPoints = along.Select(first.At).ToArray();
            Vec2[] secondPoints = across.Select(second.At).ToArray();
            firstDistance = secondDistance = 0;
            for (int i = 1; i < along.Count; i++)
            {
                double nearest = double.PositiveInfinity;
                for (int j = 1; j < across.Count; j++)
                {
                    if (MeetingFinder.TryCross(
                        firstPoints[i - 1], firstPoints[i], secondPoints[j - 1], secondPoints[j],
                        out double a, out double b) && a < nearest)
                    {
                        nearest = a;
                        firstDistance = along[i - 1] + (along[i] - along[i - 1]) * a;
                        secondDistance = across[j - 1] + (across[j] - across[j - 1]) * b;
                    }
                }

                if (nearest <= 1)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>角2つが入らない短い縁は、とばして両どなりを直接つなぐ。</summary>
        private static void SkipShortPieces(JunctionSide side)
        {
            for (int i = 1; i + 1 < side.Pieces.Count;)
            {
                JunctionEdgePiece before = side.Pieces[i - 1];
                JunctionEdgePiece piece = side.Pieces[i];
                JunctionEdgePiece after = side.Pieces[i + 1];
                double needed = (JunctionRules.CornerLength(before.Road.Class, piece.Road.Class)
                    + JunctionRules.CornerLength(piece.Road.Class, after.Road.Class)) / 2;
                if (piece.Length < needed && before.Road != after.Road
                    && TryMeet(before, after, out double end, out double start))
                {
                    before.End = end;
                    after.Start = start;
                    side.Pieces.RemoveAt(i);
                    side.Bends.RemoveAt(i);
                    side.Bends[i - 1] = new JunctionBend(Math.PI / 2, true);
                    i = Math.Max(1, i - 1);
                }
                else
                {
                    i++;
                }
            }
        }

        /// <summary>縁の交点までも届かない、短い道路。口にせず、すっかり中に入れる。</summary>
        private static JunctionArm FindStub(IEnumerable<JunctionSide> sides)
        {
            foreach (JunctionSide side in sides)
            {
                if (side.Bends.Count > 0)
                {
                    if (IsStub(side.Start, side.Pieces[0].End))
                    {
                        return side.Start;
                    }

                    if (IsStub(side.End, side.Pieces[side.Pieces.Count - 1].Start))
                    {
                        return side.End;
                    }
                }
            }

            return null;

            static bool IsStub(JunctionArm arm, double meeting) =>
                arm.IsRoadEnd && Math.Max(0, arm.Outward(meeting)) + ShortestMouth > arm.Room;
        }

        /// <summary>まっすぐに近い2本をなめらかにつなぐとき、場所から離す長さ。</summary>
        internal static double JoinLength(JunctionRoad first, JunctionRoad second) =>
            Math.Max(ShortestJoin, JoinPerWidth * Math.Abs(first.Half - second.Half));

        private static void SizeBends(JunctionSide side)
        {
            for (int i = 0; i < side.Bends.Count; i++)
            {
                JunctionEdgePiece before = side.Pieces[i];
                JunctionEdgePiece after = side.Pieces[i + 1];
                JunctionBend bend = side.Bends[i];
                if (!bend.IsCorner)
                {
                    double length = bend.Gap > OpenGap ? 0 : JoinLength(before.Road, after.Road);
                    bend.Before = bend.After = length;
                    continue;
                }

                Vec2 arriving = before.DirectionAt(before.End);
                Vec2 leaving = after.DirectionAt(after.Start);
                double between = Math.PI - Math.Atan2(Vec2.Cross(arriving, leaving), Vec2.Dot(arriving, leaving));
                double beforeWalk = before.Road.WalkWidth(before.Side, before.End);
                double afterWalk = after.Road.WalkWidth(after.Side, after.Start);
                beforeWalk = beforeWalk > 0 ? beforeWalk : afterWalk;
                afterWalk = afterWalk > 0 ? afterWalk : beforeWalk;
                bend.Cut = JunctionRules.CornerLength(before.Road.Class, after.Road.Class);
                double reach = bend.Cut / (2 * Math.Sin(between / 2));
                bend.Before = Math.Max(
                    ShortestMouth, reach + (afterWalk + beforeWalk * Math.Cos(between)) / Math.Sin(between));
                bend.After = Math.Max(
                    ShortestMouth, reach + (beforeWalk + afterWalk * Math.Cos(between)) / Math.Sin(between));
            }

            // 広い道路と狭い道路の端が集まると、縁の交点が、場所より内側に来ることがある。
            if (side.Bends.Count > 0)
            {
                JunctionBend first = side.Bends[0];
                first.Before = Math.Max(first.Before, ShortestMouth - side.Start.Outward(side.Pieces[0].End));
                JunctionBend last = side.Bends[side.Bends.Count - 1];
                last.After = Math.Max(
                    last.After, ShortestMouth - side.End.Outward(side.Pieces[side.Pieces.Count - 1].Start));
            }
        }

        /// <summary>縁に入りきらない角を、入る所まで縮める。</summary>
        private static void ShrinkBends(JunctionSide side)
        {
            for (int i = 0; i < side.Pieces.Count; i++)
            {
                JunctionBend before = i > 0 ? side.Bends[i - 1] : null;
                JunctionBend after = i < side.Bends.Count ? side.Bends[i] : null;
                double needed = (before?.After ?? 0) + (after?.Before ?? 0);
                JunctionEdgePiece piece = side.Pieces[i];
                double room = Math.Max(0, before == null ? RoomFrom(side.Start, piece.End)
                    : after == null ? RoomFrom(side.End, piece.Start)
                    : piece.Length);
                if (needed > room)
                {
                    before?.Shrink(room / needed);
                    after?.Shrink(room / needed);
                }
            }
        }

        /// <summary>縁の交点から、口を置ける所までの長さ。</summary>
        private static double RoomFrom(JunctionArm mouth, double meeting) =>
            mouth.IsRoadEnd ? mouth.Room - mouth.Outward(meeting) - ShortestMouth : double.PositiveInfinity;

        /// <summary>縁に沿う部分を、口と角の間だけにする。</summary>
        private void Trim(JunctionSide side)
        {
            for (int i = 0; i < side.Pieces.Count; i++)
            {
                JunctionEdgePiece piece = side.Pieces[i];
                piece.Start = i == 0
                    ? MouthDistance(side.Start)
                    : piece.Start + piece.Side * side.Bends[i - 1].After;
                piece.End = i == side.Pieces.Count - 1
                    ? MouthDistance(side.End)
                    : piece.End - piece.Side * side.Bends[i].Before;
                if (piece.Length < 0)
                {
                    piece.Start = piece.End = (piece.Start + piece.End) / 2;
                }
            }
        }

        /// <summary>広い口どうしの組。同じ広さなら、通り抜ける道路、まっすぐに近い組、番号の小さい道路の順に選ぶ。</summary>
        private (JunctionArm First, JunctionArm Second)? FindMain()
        {
            var pairs =
                from i in Enumerable.Range(0, Mouths.Count)
                from j in Enumerable.Range(i + 1, Mouths.Count - i - 1)
                let first = Mouths[i]
                let second = Mouths[j]
                let isSame = first.Road == second.Road && first.Sign != second.Sign
                let bend = Math.Abs(Math.PI - GapTo(first, second))
                orderby Math.Round(Math.Min(first.Road.Half, second.Road.Half), 2) descending, isSame descending,
                    Math.Round(bend, 6), Math.Min(first.Road.Id, second.Road.Id), i, j
                select ((JunctionArm, JunctionArm)?)(first, second);
            return pairs.FirstOrDefault();
        }
    }
}
