using System;
using System.Collections.Generic;
using System.Linq;

namespace RoadGenerator.Core
{
    /// <summary>交差点と、道路の交わりが、目安から外れていないかを調べる。</summary>
    public static class JunctionChecker
    {
        private const int MostMouths = 4;
        private const double SmallestAngle = 60 * Math.PI / 180;

        /// <summary>道路構造令の、交差点の近くの勾配の上限。</summary>
        private const double SteepestGrade = 0.025;

        /// <summary>勾配を調べる、口からの長さ（m）。</summary>
        private const double GradeLength = 10;

        /// <summary>道路構造令の、車道の上に空ける高さ（m）。</summary>
        private const double LowestRoom = 4.5;

        /// <summary>高さがずれているとみなす差（m）。</summary>
        private const double SmallestMismatch = 0.01;

        /// <summary>計算の丸め。目安ちょうどのものを、外れたとみなさないため。</summary>
        private const double Rounding = 1e-6;

        /// <summary>指定した道路に関わる交差点と交わりだけを調べる。</summary>
        public static IReadOnlyList<PlacedWarning> Check(RoadIndex index, IEnumerable<int> roadIds)
        {
            var ids = new HashSet<int>(roadIds);
            return JunctionFinder.Find(index, ids).SelectMany(junction => CheckJunction(index, junction))
                .Concat(index.Network.Crossings
                    .Where(crossing => !crossing.IsIgnored && ids.Any(crossing.Uses))
                    .SelectMany(crossing => CheckCrossing(index, crossing)))
                .Concat(ids.OrderBy(id => id).SelectMany(id => CheckCrosswalks(index, id)))
                .ToArray();
        }

        private static IEnumerable<PlacedWarning> CheckJunction(RoadIndex index, Junction junction)
        {
            if (junction.Mouths.Count > MostMouths)
            {
                yield return At(junction.Position, RoadWarningKind.ManyMouths, junction.Mouths.Count, MostMouths);
            }

            double angle = junction.Outline.Sides.SelectMany(side => side.Bends).Select(bend => bend.Gap)
                .DefaultIfEmpty(Math.PI).Min();
            if (angle < SmallestAngle - Rounding)
            {
                yield return At(junction.Position, RoadWarningKind.SharpCrossing, angle, SmallestAngle);
            }

            double grade = junction.Mouths.Select(mouth => GradeOutside(index.Shape(mouth.RoadId), mouth))
                .DefaultIfEmpty(0).Max();
            if (grade > SteepestGrade + Rounding)
            {
                yield return At(junction.Position, RoadWarningKind.SteepJunction, grade, SteepestGrade);
            }

            foreach (JunctionMouth mouth in junction.Mouths.Where(mouth => mouth.Layout.IsReduced))
            {
                Vec3 position = index.Shape(mouth.RoadId).PointAt(mouth.Distance).Position;
                yield return At(position, RoadWarningKind.NoRoomForEquipment, 0, 0);
            }

            foreach (JunctionCorner corner in junction.Corners.Where(corner => corner.IsShortened))
            {
                yield return At(new Vec3(corner.Position, junction.Position.Y), RoadWarningKind.ShortCorner, 0, 0);
            }
        }

        /// <summary>口のすぐ外で、いちばん急な勾配。</summary>
        private static double GradeOutside(RoadShape shape, JunctionMouth mouth) =>
            Enumerable.Range(0, (int)GradeLength + 1)
                .Select(along => mouth.Distance + (mouth.LeavesForward ? along : -along))
                .Where(distance => distance >= 0 && distance <= shape.Length)
                .Select(distance => Math.Abs(shape.PointAt(distance).Grade)).DefaultIfEmpty(0).Max();

        private static IEnumerable<PlacedWarning> CheckCrossing(RoadIndex index, RoadCrossing crossing)
        {
            RoadShape first = index.Shape(crossing.FirstRoadId);
            RoadShape second = index.Shape(crossing.SecondRoadId);
            if (crossing.Kind == CrossingKind.TooSharp)
            {
                yield return At(
                    crossing.Position, RoadWarningKind.TooSharpCrossing, 0, CrossingUpdater.SharpestAngle);
            }
            else if (first != null && second != null)
            {
                double gap = Math.Abs(
                    first.Heights.HeightAt(crossing.FirstDistance) - second.Heights.HeightAt(crossing.SecondDistance));
                double room = gap - SectionProfile.SideDepth;
                if (crossing.Kind == CrossingKind.Separate && room < LowestRoom - Rounding)
                {
                    yield return At(crossing.Position, RoadWarningKind.LowClearance, room, LowestRoom);
                }
                else if (crossing.Kind == CrossingKind.Junction && gap >= SmallestMismatch)
                {
                    yield return At(crossing.Position, RoadWarningKind.HeightMismatch, gap, 0);
                }
            }
        }

        private static IEnumerable<PlacedWarning> CheckCrosswalks(RoadIndex index, int roadId) =>
            index.ExtrasOf(roadId).Crosswalks.Where(crosswalk => !crosswalk.IsVisible).Select(crosswalk => At(
                index.Shape(roadId).PointAt((crosswalk.Start + crosswalk.End) / 2).Position,
                RoadWarningKind.HiddenCrosswalk, 0, 0));

        private static PlacedWarning At(Vec3 position, RoadWarningKind kind, double value, double limit) =>
            new PlacedWarning(position, new RoadWarning(kind, 0, value, limit));
    }
}
