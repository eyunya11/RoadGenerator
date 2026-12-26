using System.Collections.Generic;
using System.Linq;

namespace RoadGenerator.Core
{
    /// <summary>交差点。保存はせず、道路と交わりから毎回求める。</summary>
    public sealed class Junction
    {
        internal Junction(
            JunctionOutline outline, IReadOnlyList<int> placeIds, IReadOnlyList<int> roadIds,
            IReadOnlyList<JunctionMouth> mouths, IReadOnlyList<JunctionCorner> corners,
            IReadOnlyList<(int RoadId, RoadGap Gap)> gaps, Vec3 position, JunctionControl control,
            JunctionControl automaticControl, JunctionControl chosenControl)
        {
            Outline = outline;
            PlaceIds = placeIds;
            RoadIds = roadIds;
            Mouths = mouths;
            Corners = corners;
            Gaps = gaps;
            Position = position;
            Control = control;
            AutomaticControl = automaticControl;
            ChosenControl = chosenControl;
        }

        /// <summary>含まれる点と交わりの、いちばん小さい番号。</summary>
        public int Id => PlaceIds[0];

        /// <summary>含まれる点と交わりの番号。小さい順。</summary>
        public IReadOnlyList<int> PlaceIds { get; }

        /// <summary>関わる道路の番号。中にすっかり入った道路も含む。小さい順。</summary>
        public IReadOnlyList<int> RoadIds { get; }

        /// <summary>上から見て時計回り。</summary>
        public IReadOnlyList<JunctionMouth> Mouths { get; }

        /// <summary>同じ番号の口と、次の口の間。</summary>
        public IReadOnlyList<JunctionCorner> Corners { get; }

        /// <summary>道路のメッシュを切る区間。</summary>
        public IReadOnlyList<(int RoadId, RoadGap Gap)> Gaps { get; }

        /// <summary><see cref="Id"/> の点か交わりの位置。</summary>
        public Vec3 Position { get; }

        /// <summary>優先の決め方。<see cref="JunctionControl.Auto"/> にはならない。</summary>
        public JunctionControl Control { get; }

        /// <summary>手で変えなければ決まる、優先の決め方。</summary>
        public JunctionControl AutomaticControl { get; }

        /// <summary>手で選んだ、優先の決め方。選んでいなければ <see cref="JunctionControl.Auto"/>。</summary>
        public JunctionControl ChosenControl { get; }

        /// <summary>手で変えた、信号の形と秒数。変えていなければ空。書き換えても、道路網には入らない。</summary>
        public SignalEdit Signal => Outline.Equipment.Signal.Clone();

        /// <summary>通る道路の形が同じとき、交差点の形、線、置く物も同じか。</summary>
        public bool HasSameShape(Junction other) =>
            Control == other.Control && (Control != JunctionControl.Signal
                || (Outline.Equipment.Signal.Style == other.Outline.Equipment.Signal.Style
                    && Outline.Equipment.Signal.Age == other.Outline.Equipment.Signal.Age))
            && PlaceIds.SequenceEqual(other.PlaceIds) && Gaps.SequenceEqual(other.Gaps)
            && Mouths.Count == other.Mouths.Count
            && Mouths.Zip(other.Mouths, (a, b) => a.Layout.IsSame(b.Layout)).All(isSame => isSame);

        /// <summary>中央分離帯を、交差点の中で切るか。</summary>
        internal bool CutsMedian => Control == JunctionControl.Signal;

        /// <summary>車道の外周。</summary>
        internal JunctionOutline Outline { get; }
    }
}
