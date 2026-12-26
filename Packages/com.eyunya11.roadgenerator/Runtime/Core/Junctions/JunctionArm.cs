using System;

namespace RoadGenerator.Core
{
    /// <summary>場所から出ていく道路。</summary>
    internal sealed class JunctionArm
    {
        private const double LookAhead = 10;
        private const double FarthestReach = 100;

        /// <param name="sign">終点へ向かうなら1、始点へ向かうなら-1。</param>
        /// <param name="isInside">隣の場所まで、交差点の中に入っているか。</param>
        public JunctionArm(JunctionRoad road, JunctionPass pass, int sign, bool isInside)
        {
            Road = road;
            Pass = pass;
            Sign = sign;
            Distance = DistanceOf(road, pass);
            JunctionPass next = Next;
            Target = isInside ? next : null;

            double end = sign > 0 ? road.Shape.Length : 0;
            Room = Math.Abs(end - Distance);
            IsRoadEnd = next == null;
            Limit = isInside ? DistanceOf(road, next) : Distance + sign * FarthestReach;
            NearLimit = next == null || Outward(DistanceOf(road, next)) > FarthestReach ? Limit : DistanceOf(road, next);

            Vec2 line = road.Shape.Plan.PointAt(Distance + sign * Math.Min(LookAhead, Room)).Position
                - road.Shape.Plan.PointAt(Distance).Position;
            Angle = Math.Atan2(line.X, line.Z);
        }

        public JunctionRoad Road { get; }

        public JunctionPass Pass { get; }

        public int Sign { get; }

        /// <summary>場所の、道路に沿った距離。</summary>
        public double Distance { get; }

        /// <summary>縁を調べる所の終わり。道路の端や、隣の場所を越えることがある。</summary>
        public double Limit { get; }

        /// <summary>隣の場所までで、縁を調べる所の終わり。</summary>
        public double NearLimit { get; }

        /// <summary>道路に沿った、隣の場所。なければ null。</summary>
        public JunctionPass Next => Sign > 0 ? Pass.Next : Pass.Previous;

        /// <summary>中に入った道路の、反対側の場所。口になるなら null。</summary>
        public JunctionPass Target { get; }

        public bool IsMouth => Target == null;

        /// <summary>場所から、道路の端までの長さ。</summary>
        public double Room { get; }

        /// <summary>
        /// この先に、ほかの場所がないか。あれば、口が道路に入らなくても縮めず、その場所とまとめる。
        /// </summary>
        public bool IsRoadEnd { get; }

        /// <summary>北から時計回りに測った向き。</summary>
        public double Angle { get; }

        /// <summary>場所から外へ向かって、どれだけ離れているか。</summary>
        public double Outward(double distance) => (distance - Distance) * Sign;

        /// <summary>同じ道路の、別の場所の距離。</summary>
        public double DistanceOf(JunctionPass pass) => DistanceOf(Road, pass);

        private static double DistanceOf(JunctionRoad road, JunctionPass pass) =>
            Math.Max(0, Math.Min(road.Shape.Length, pass.Distance));
    }
}
