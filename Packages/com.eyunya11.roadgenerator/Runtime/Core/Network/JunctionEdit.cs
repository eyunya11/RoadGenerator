using System;
using System.Collections.Generic;
using System.Linq;

namespace RoadGenerator.Core
{
    /// <summary>交差点の、手で変えた所。</summary>
    [Serializable]
    public class JunctionEdit
    {
        /// <summary>この変更が付いている、点か交わりの番号。</summary>
        public List<int> PlaceIds = new List<int>();

        public JunctionControl Control;

        /// <summary>この場所から出ていく道路ごとの変更。</summary>
        public List<MouthEdit> Mouths = new List<MouthEdit>();

        /// <summary>信号の形と秒数の変更。</summary>
        public SignalEdit Signal = new SignalEdit();

        /// <summary>何も変えていないか。</summary>
        public bool IsEmpty =>
            Control == JunctionControl.Auto && Signal.IsEmpty && Mouths.All(mouth => mouth.IsEmpty);

        public JunctionEdit Clone()
        {
            var copy = (JunctionEdit)MemberwiseClone();
            copy.PlaceIds = PlaceIds.ToList();
            copy.Mouths = Mouths.Select(mouth => mouth.Clone()).ToList();
            copy.Signal = Signal.Clone();
            return copy;
        }
    }
}
