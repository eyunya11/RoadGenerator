using System;
using System.Collections.Generic;

namespace RoadGenerator.Core
{
    /// <summary>「止まれ」の標識と信号を、交差点や、押しボタン式の横断歩道に置く。</summary>
    public static class JunctionObjects
    {
        /// <summary>
        /// 車道の端から、標識や信号の柱の中心までの長さ（m）。標識の一辺0.8 mの板の端が、車道から0.25 m離れる。
        /// </summary>
        internal const double PostDistance = 0.65;

        /// <param name="signs">標識の種類。1つの交差点の中では、どの口も同じものにする。</param>
        /// <param name="ages">交差点で決めていないときの、信号の灯器の新旧。</param>
        /// <returns>口の順。信号では、柱、柱に付ける物の順。</returns>
        public static IReadOnlyList<JunctionObject> Place(
            Junction junction, MeshQuality quality, StopSignStyle signs = StopSignStyle.Mixed,
            SignalAge ages = SignalAge.Auto)
        {
            var placed = new List<JunctionObject>();
            if (!quality.Objects)
            {
                return placed;
            }

            if (junction.Control == JunctionControl.Signal)
            {
                return SignalPlacer.Place(junction, quality, ages);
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

        /// <summary>途中の横断歩道の、押しボタン式の信号。</summary>
        /// <param name="ages">灯器の新旧。</param>
        /// <returns>柱、柱に付ける物の順。押しボタンがないか、横断歩道を描かないなら空。</returns>
        public static IReadOnlyList<JunctionObject> PlaceAt(
            PlacedCrosswalk crosswalk, RoadShape shape, RoadType type, IReadOnlyList<RoadRange> ranges,
            MeshQuality quality, SignalAge ages = SignalAge.Auto) =>
            quality.Objects && crosswalk.IsVisible && crosswalk.HasButton
                ? SignalPlacer.PlaceAt(crosswalk, shape, type, ranges, quality, ages)
                : Array.Empty<JunctionObject>();

        /// <summary>交差点で新旧を決めていないときに使う、灯器の新旧。</summary>
        /// <param name="ages">道路網の全体の設定。</param>
        public static SignalAge AutomaticAge(Junction junction, SignalAge ages) =>
            SignalPlacer.IsOld(junction.Id, ages) ? SignalAge.Old : SignalAge.New;

        /// <summary>混ぜるときは、番号だけで決める。作り直しても、ほかの所を直しても変わらない。</summary>
        private static JunctionObjectKind KindFor(int junctionId, StopSignStyle signs)
        {
            bool isEnglish = signs == StopSignStyle.English
                || (signs == StopSignStyle.Mixed && Scrambler.Scramble((uint)junctionId) >> 31 == 1);
            return isEnglish ? JunctionObjectKind.StopSignEnglish : JunctionObjectKind.StopSign;
        }
    }
}
