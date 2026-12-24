using System.Linq;

namespace RoadGenerator.Core.Tests
{
    /// <summary>テストで使う道路。</summary>
    public static class TestRoads
    {
        public static RoadType Type(string id) => StandardRoadTypes.All.Single(t => t.Id == id);

        public static RoadShape Shape(RoadType type, params Vec3[] points)
        {
            RoadCorner[] corners = points.Skip(1).Take(points.Length - 2)
                .Select(p => new RoadCorner { Position = p }).ToArray();
            return Shape(type, points[0], corners, points[points.Length - 1]);
        }

        public static RoadShape Shape(RoadType type, Vec3 start, RoadCorner[] corners, Vec3 end)
        {
            SectionLayout layout = SectionLayout.Build(type.Ground, true);
            PlanCurve plan = PlanSolver.Solve(start.Plan, corners, end.Plan, layout.LeftWidth, layout.RightWidth);
            return new RoadShape(
                plan, ProfileSolver.Solve(
                    plan, start.Y, corners, new RoadHeight[0], end.Y, DesignStandard.For(type.DesignSpeed)));
        }

        public static RoadShape Straight(RoadType type, double length = 100) =>
            Shape(type, new Vec3(0, 0, 0), new Vec3(length, 0, 0));

        /// <summary>左右のカーブと、上り下りのある道路。</summary>
        public static RoadShape Winding(RoadType type) =>
            Shape(type, new Vec3(0, 0, 0), new Vec3(120, 6, 0), new Vec3(150, 2, 110), new Vec3(290, 9, 90));
    }
}
