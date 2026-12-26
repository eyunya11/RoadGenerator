using System;

namespace RoadGenerator.Core
{
    /// <summary>交差点から出ていく道路1本分の、手で変えた設備。</summary>
    [Serializable]
    public class MouthEdit
    {
        public int RoadId;

        /// <summary>道路の終点へ向かって出ていくほうか。</summary>
        public bool LeavesForward;

        public EquipmentChoice Crosswalk;

        public EquipmentChoice StopLine;

        /// <summary>「止まれ」の文字と標識。</summary>
        public EquipmentChoice StopSign;

        /// <summary>何も変えていないか。</summary>
        public bool IsEmpty => Crosswalk == EquipmentChoice.Auto && StopLine == EquipmentChoice.Auto
            && StopSign == EquipmentChoice.Auto;

        public EquipmentChoice ChoiceOf(EquipmentKind kind) => kind switch
        {
            EquipmentKind.Crosswalk => Crosswalk,
            EquipmentKind.StopLine => StopLine,
            _ => StopSign,
        };

        internal void Choose(EquipmentKind kind, EquipmentChoice choice)
        {
            switch (kind)
            {
                case EquipmentKind.Crosswalk:
                    Crosswalk = choice;
                    break;
                case EquipmentKind.StopLine:
                    StopLine = choice;
                    break;
                default:
                    StopSign = choice;
                    break;
            }
        }

        public MouthEdit Clone() => (MouthEdit)MemberwiseClone();

        internal bool IsSameMouth(MouthEdit other) => RoadId == other.RoadId && LeavesForward == other.LeavesForward;
    }
}
