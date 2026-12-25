using System.Collections.Generic;
using System.Linq;

namespace RoadGenerator.Core
{
    /// <summary>交差点の種類と、口に付ける設備を決める。</summary>
    public static class EquipmentRules
    {
        private const int FewestForSignal = 3;
        private const int MouthsOfCross = 4;

        /// <summary>交わる道路から、交差点の種類を決める。</summary>
        /// <returns><see cref="JunctionControl.Auto"/> は返さない。</returns>
        public static JunctionControl ControlFor(IReadOnlyList<MouthTraits> mouths)
        {
            int lines = mouths.Count(mouth => mouth.HasCenterLine);
            return lines == 0 ? JunctionControl.None
                : lines >= FewestForSignal && mouths.Any(mouth => mouth.HasSidewalk) ? JunctionControl.Signal
                : JunctionControl.Stop;
        }

        /// <param name="control"><see cref="JunctionControl.Auto"/> 以外。</param>
        /// <param name="edits">手で変えた所。口と同じ並び。変えていない口は null。</param>
        public static IReadOnlyList<MouthEquipment> Decide(
            IReadOnlyList<MouthTraits> mouths, JunctionControl control, IReadOnlyList<MouthEdit> edits)
        {
            // 中央線のある道路が、ない道路を横切る十字では、幅にかかわらず、中央線のある道路が優先になる。
            bool isByLine = mouths.Count >= MouthsOfCross && mouths.Count(mouth => mouth.HasCenterLine) == 2;
            return mouths.Select((mouth, i) => DecideOne(
                mouth, control, isByLine ? !mouth.HasCenterLine : !mouth.IsMain, edits[i])).ToArray();
        }

        /// <param name="yields">優先でない側か。</param>
        private static MouthEquipment DecideOne(MouthTraits mouth, JunctionControl control, bool yields, MouthEdit edit)
        {
            bool isStop = control == JunctionControl.Stop;
            bool stops = control == JunctionControl.Signal || (isStop && yields);
            return new MouthEquipment(
                Choose(edit?.Crosswalk, stops && mouth.HasBothSidewalks),
                mouth.HasEntry && Choose(edit?.StopLine, stops),
                mouth.HasEntry && isStop && Choose(edit?.StopSign, yields));
        }

        private static bool Choose(EquipmentChoice? choice, bool automatic) =>
            choice == EquipmentChoice.On || (choice != EquipmentChoice.Off && automatic);
    }
}
