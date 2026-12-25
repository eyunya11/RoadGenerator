using System;
using System.Collections.Generic;
using System.Linq;

namespace RoadGenerator.Core
{
    /// <summary>交差点の計算に使う、道路1本分の形。左右は、始点から終点を見た向き。</summary>
    internal sealed class JunctionRoad
    {
        private const double AtSample = 1e-6;

        private readonly IReadOnlyList<double> _samples;
        private readonly SectionPlan _sections;

        public JunctionRoad(RoadIndex index, int roadId)
        {
            Road road = index.Network.FindRoad(roadId);
            Id = roadId;
            Ranges = road.Ranges;
            Shape = index.Shape(roadId);
            Type = StandardRoadTypes.OrMissing(index.Types.Find(road.TypeId));
            Half = MainRoad.WidthOf(Type) / 2;
            Class = JunctionRules.ClassOf(Type);
            _samples = index.Samples(roadId);
            _sections = new SectionPlan(Type, road.Ranges, MeshQuality.Collision, Shape.Length);
        }

        public int Id { get; }

        public IReadOnlyList<RoadRange> Ranges { get; }

        public RoadShape Shape { get; }

        public RoadType Type { get; }

        /// <summary>車道の幅の半分。</summary>
        public double Half { get; }

        public int Class { get; }

        /// <summary>その場所の断面。場所ごとの変更も入る。</summary>
        public SectionLayout LayoutAt(double distance) => _sections.PieceAt(distance).Middle.Layout;

        public RoadSection SectionAt(double distance) => _sections.PieceAt(distance).Section;

        /// <summary>車道の外の、縁石を含む歩道の幅。歩道がなければ0。</summary>
        /// <param name="side">左なら1、右なら-1。</param>
        public double WalkWidth(int side, double distance)
        {
            SectionLayout layout = LayoutAt(distance);
            double outer = side > 0 ? layout.LeftWidth : layout.RightWidth;
            double walk = side > 0 ? layout.LeftWalkEdge : layout.RightWalkEdge;
            return walk < outer ? outer - Half : 0;
        }

        /// <summary>車道の縁。道路の端より先は、まっすぐ延ばす。</summary>
        /// <param name="side">左なら1、右なら-1。</param>
        public Vec2 EdgeAt(int side, double distance)
        {
            PlanPoint point = Shape.Plan.PointAt(distance);
            double beyond = distance < 0 ? distance : Math.Max(0, distance - Shape.Length);
            return point.Position + point.Direction.Left() * (side * Half) + point.Direction * beyond;
        }

        /// <summary>縁を、短い直線に分ける距離。両端を含む。</summary>
        public List<double> Between(double from, double to)
        {
            double low = Math.Min(from, to) + AtSample;
            double high = Math.Max(from, to) - AtSample;
            IEnumerable<double> inside = _samples.Where(distance => distance > low && distance < high);
            return (from <= to ? inside : inside.Reverse()).Prepend(from).Append(to).ToList();
        }
    }
}
