using System.Collections.Generic;

namespace RoadGenerator.Core
{
    /// <summary>交差点から出ていく道路1本分。</summary>
    public sealed class JunctionMouth
    {
        internal JunctionMouth(
            int roadId, IReadOnlyList<int> placeIds, bool leavesForward, double distance, bool isMain,
            MouthLayout layout, MouthEquipment automatic, MouthEquipment wanted, MouthEdit edit)
        {
            RoadId = roadId;
            PlaceIds = placeIds;
            LeavesForward = leavesForward;
            Distance = distance;
            IsMain = isMain;
            Layout = layout;
            Automatic = automatic;
            Wanted = wanted;
            Edit = edit;
        }

        public int RoadId { get; }

        /// <summary>この口がある、点か交わりの番号。</summary>
        public int PlaceId => PlaceIds[0];

        /// <summary>道路の終点へ向かって出ていくか。</summary>
        public bool LeavesForward { get; }

        /// <summary>道路のメッシュを切る距離。</summary>
        public double Distance { get; }

        /// <summary>主の道路の口か。</summary>
        public bool IsMain { get; }

        /// <summary>設備とその場所。</summary>
        public MouthLayout Layout { get; }

        /// <summary>この交差点の種類で、手で変えなければ付く設備。</summary>
        public MouthEquipment Automatic { get; }

        /// <summary>道路に入れば付く設備。入らずに外したものは、<see cref="Layout"/> にはない。</summary>
        public MouthEquipment Wanted { get; }

        /// <summary>
        /// この口がある、点か交わりの番号のすべて。小さい順。ほとんど同じ場所で、ほかの道路とも交わると2つ以上になる。
        /// </summary>
        internal IReadOnlyList<int> PlaceIds { get; }

        /// <summary>手で変えた所。なければ null。</summary>
        internal MouthEdit Edit { get; }

        public EquipmentChoice ChoiceOf(EquipmentKind kind) => Edit?.ChoiceOf(kind) ?? EquipmentChoice.Auto;
    }
}
