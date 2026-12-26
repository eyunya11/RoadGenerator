using System;
using System.Collections.Generic;
using System.Linq;

namespace RoadGenerator.Core
{
    /// <summary>口に付ける設備と、その場所。距離は、どれも道路の始点から中心線に沿って測る。</summary>
    public sealed class MouthLayout
    {
        private const double Rounding = 1e-6;

        private readonly double _crosswalkMiddle;
        private readonly double _crosswalkSlant;

        /// <param name="sign">口が道路の終点へ向かって出ていくなら1、始点へ向かうなら-1。</param>
        /// <param name="crosswalkMiddle">横断歩道の交差点側の端が、中心線を横切る距離。</param>
        /// <param name="crosswalkSlant">左へ1 m移るごとに、交差点側の端の距離が増える長さ。</param>
        /// <param name="stopLineStart">停止線の、交差点側の端。</param>
        internal MouthLayout(
            MouthEquipment equipment, bool isReduced, int sign, double crosswalkWidth, double crosswalkMiddle,
            double crosswalkSlant, double stopLineStart, IReadOnlyList<(double Left, double Right)> entryLanes,
            IReadOnlyList<(double Left, double Right)> exitLanes)
        {
            Equipment = equipment;
            IsReduced = isReduced;
            Sign = sign;
            CrosswalkWidth = crosswalkWidth;
            _crosswalkMiddle = crosswalkMiddle;
            _crosswalkSlant = crosswalkSlant;
            StopLineStart = stopLineStart;
            EntryLanes = entryLanes;
            ExitLanes = exitLanes;
            if (equipment.HasStopSign)
            {
                TextStart = StopLineEnd + sign * MarkSizes.TextGap;
            }
        }

        public MouthEquipment Equipment { get; }

        /// <summary>道路が短く、横断歩道、停止線、文字のどれかを外したか。</summary>
        public bool IsReduced { get; private set; }

        /// <summary>横断歩道の、道路に沿った幅。なければ0。</summary>
        public double CrosswalkWidth { get; }

        /// <summary>停止線の、交差点側の端。停止線がなければ、あるとした場合の場所。</summary>
        public double StopLineStart { get; }

        /// <summary>停止線の、入ってくる車の側の端。</summary>
        public double StopLineEnd => StopLineStart + Sign * MarkSizes.StopLine;

        /// <summary>交差点に入る車線の、左と右の端の位置。左から順。</summary>
        public IReadOnlyList<(double Left, double Right)> EntryLanes { get; }

        /// <summary>交差点から出る車線の、左と右の端の位置。出ていく向きに見て、左から順。</summary>
        public IReadOnlyList<(double Left, double Right)> ExitLanes { get; }

        /// <summary>「止まれ」の文字の、交差点側の端。書かなければ null。</summary>
        public double? TextStart { get; private set; }

        /// <summary>口から出ていく向き。終点へ向かうなら1、始点へ向かうなら-1。</summary>
        internal int Sign { get; }

        /// <summary>横断歩道の、交差点側の端。</summary>
        /// <param name="left">中心線から左へ測った位置。</param>
        public double CrosswalkStartAt(double left) => _crosswalkMiddle + _crosswalkSlant * left;

        /// <summary>中心線から左右への範囲を、横断歩道が横切る距離の範囲。</summary>
        internal (double Start, double End) CrosswalkBetween(double left, double right)
        {
            double width = Sign * CrosswalkWidth;
            double first = CrosswalkStartAt(left);
            double second = CrosswalkStartAt(right);
            return (Math.Min(first, second) + Math.Min(0, width), Math.Max(first, second) + Math.Max(0, width));
        }

        /// <summary>横断歩道の交差点側の端のうち、いちばん交差点に近い距離。</summary>
        /// <param name="half">車道の幅の半分。</param>
        internal double CrosswalkInnerEnd(double half) => Sign > 0
            ? Math.Min(CrosswalkStartAt(half), CrosswalkStartAt(-half))
            : Math.Max(CrosswalkStartAt(half), CrosswalkStartAt(-half));

        /// <summary>文字が入らなければ、書くのをやめる。</summary>
        /// <param name="end">文字を書いてよい所の終わり。</param>
        internal void FitText(double end)
        {
            if (TextStart != null && (end - TextStart.Value) * Sign < MarkSizes.TextLength - Rounding)
            {
                TextStart = null;
                IsReduced = true;
            }
        }

        internal bool IsSame(MouthLayout other) =>
            Equipment.HasCrosswalk == other.Equipment.HasCrosswalk && Equipment.HasStopLine == other.Equipment.HasStopLine
            && Equipment.HasStopSign == other.Equipment.HasStopSign && Sign == other.Sign
            && CrosswalkWidth == other.CrosswalkWidth && _crosswalkMiddle == other._crosswalkMiddle
            && _crosswalkSlant == other._crosswalkSlant && StopLineStart == other.StopLineStart
            && TextStart == other.TextStart && EntryLanes.SequenceEqual(other.EntryLanes);

        /// <summary>向かい合う口の「止まれ」と、同じ所に文字を書くことになるか。</summary>
        internal bool SharesTextLane(MouthLayout facing) =>
            Equipment.HasStopSign && facing.Equipment.HasStopSign
            && EntryLanes.Any(lane => facing.EntryLanes.Any(other =>
                Math.Min(lane.Left, other.Left) - Math.Max(lane.Right, other.Right) > Rounding));
    }
}
