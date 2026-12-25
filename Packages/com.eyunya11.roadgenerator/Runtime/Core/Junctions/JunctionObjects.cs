using System.Collections.Generic;

namespace RoadGenerator.Core
{
    /// <summary>「止まれ」の標識を、交差点に置く。</summary>
    public static class JunctionObjects
    {
        /// <summary>車道の端から、標識の柱の中心までの長さ（m）。一辺0.8 mの板の端が、車道から0.25 m離れる。</summary>
        private const double PostDistance = 0.65;

        /// <param name="signs">標識の種類。1つの交差点の中では、どの口も同じものにする。</param>
        /// <returns>口の順。</returns>
        public static IReadOnlyList<JunctionObject> Place(
            Junction junction, MeshQuality quality, StopSignStyle signs = StopSignStyle.Mixed)
        {
            var placed = new List<JunctionObject>();
            if (!quality.Objects)
            {
                return placed;
            }

            JunctionObjectKind kind = KindFor(junction.Id, signs);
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
                    kind, new Vec3(position, height), point.Direction * mouth.Sign));
            }

            return placed;
        }

        /// <summary>混ぜるときは、番号だけで決める。作り直しても、ほかの所を直しても変わらない。</summary>
        private static JunctionObjectKind KindFor(int junctionId, StopSignStyle signs)
        {
            bool isEnglish = signs == StopSignStyle.English
                || (signs == StopSignStyle.Mixed && (Scramble((uint)junctionId) & 1) == 1);
            return isEnglish ? JunctionObjectKind.StopSignEnglish : JunctionObjectKind.StopSign;
        }

        /// <summary>近い番号どうしでも、決まった並びにならない数にする（MurmurHash3の仕上げの計算）。</summary>
        private static uint Scramble(uint value)
        {
            unchecked
            {
                value = (value ^ (value >> 16)) * 0x85ebca6b;
                value = (value ^ (value >> 13)) * 0xc2b2ae35;
                return value ^ (value >> 16);
            }
        }
    }
}
