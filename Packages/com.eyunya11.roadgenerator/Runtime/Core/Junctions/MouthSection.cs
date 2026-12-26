using System.Collections.Generic;
using System.Linq;

namespace RoadGenerator.Core
{
    /// <summary>口の所の、道路の断面。</summary>
    internal sealed class MouthSection
    {
        /// <summary>中央線のない道路で、これより狭ければ、停止線を車道の幅いっぱいに引く（m）。</summary>
        private const double NarrowRoad = 4;

        private const double Tolerance = 1e-9;

        private readonly SectionLayout _layout;

        /// <param name="sign">口が道路の終点へ向かって出ていくなら1、始点へ向かうなら-1。</param>
        public MouthSection(JunctionRoad road, double distance, int sign)
        {
            _layout = road.LayoutAt(distance);
            List<SectionBand> bands = road.SectionAt(distance).Bands;
            EntryLanes = FindLanes(bands, _layout, sign < 0);
            ExitLanes = FindLanes(bands, _layout, sign > 0);
            if (sign < 0)
            {
                ExitLanes = ExitLanes.Reverse().ToArray();
            }
        }

        /// <summary>交差点に入る車線の、左と右の端の位置。左から順。</summary>
        public IReadOnlyList<(double Left, double Right)> EntryLanes { get; }

        /// <summary>交差点から出る車線の、左と右の端の位置。出ていく向きに見て、左から順。</summary>
        public IReadOnlyList<(double Left, double Right)> ExitLanes { get; }

        public double CrosswalkWidth => MarkSizes.CrosswalkWidthOn(_layout);

        public MouthTraits CreateTraits(bool isMain)
        {
            bool hasLeft = _layout.LeftWalkEdge < _layout.LeftWidth;
            bool hasRight = _layout.RightWalkEdge < _layout.RightWidth;
            return new MouthTraits
            {
                HasCenterLine = MarkSizes.HasCenterLine(_layout),
                HasSidewalk = hasLeft || hasRight,
                HasBothSidewalks = hasLeft && hasRight,
                IsMain = isMain,
                HasEntry = EntryLanes.Count > 0,
            };
        }

        /// <param name="isForward">始点から終点へ進む車線を探すか。</param>
        /// <returns>左から順。</returns>
        internal static IReadOnlyList<(double Left, double Right)> FindLanes(
            List<SectionBand> bands, SectionLayout layout, bool isForward)
        {
            LaneDirection wanted = isForward ? LaneDirection.Forward : LaneDirection.Backward;
            var lanes = new List<(double Left, double Right)>();
            for (int i = 0; i < bands.Count; i++)
            {
                if (bands[i].Kind != BandKind.Lane
                    || (bands[i].Direction != wanted && bands[i].Direction != LaneDirection.Both))
                {
                    continue;
                }

                (double left, double right) = (layout.BandEdges[i], layout.BandEdges[i + 1]);
                if (bands[i].Direction == LaneDirection.Both && 2 * layout.CarriagewayHalf >= NarrowRoad - Tolerance)
                {
                    // 進む車から見て左の半分。
                    double middle = (left + right) / 2;
                    (left, right) = isForward ? (left, middle) : (middle, right);
                }

                lanes.Add((left, right));
            }

            return lanes;
        }
    }
}
