using System.Collections.Generic;

namespace RoadGenerator.Core
{
    /// <summary>「止まれ」の標識を、交差点に置く。</summary>
    public static class JunctionObjects
    {
        /// <summary>車道の端から、標識の柱の中心までの長さ（m）。一辺0.8 mの板の端が、車道から0.25 m離れる。</summary>
        private const double PostDistance = 0.65;

        /// <returns>口の順。</returns>
        public static IReadOnlyList<JunctionObject> Place(Junction junction, MeshQuality quality)
        {
            var placed = new List<JunctionObject>();
            if (!quality.Objects)
            {
                return placed;
            }

            foreach (JunctionArm mouth in junction.Outline.Mouths)
            {
                if (!junction.Outline.Equipment.LayoutOf(mouth).Equipment.HasStopSign)
                {
                    continue;
                }

                // 入ってくる車の左は、出ていく向きの右。
                double distance = junction.Outline.MouthDistance(mouth);
                double offset = -mouth.Sign * (mouth.Road.Half + PostDistance);
                RoadPoint point = mouth.Road.Shape.PointAt(distance);
                Vec2 position = point.Position.Plan + point.Direction.Left() * offset;
                var plan = new SectionPlan(mouth.Road.Type, mouth.Road.Ranges, quality, mouth.Road.Shape.Length);
                double height = point.Position.Y + plan.PieceAt(distance).At(distance).Layout.HeightAt(offset);
                placed.Add(new JunctionObject(
                    JunctionObjectKind.StopSign, new Vec3(position, height), point.Direction * mouth.Sign));
            }

            return placed;
        }
    }
}
