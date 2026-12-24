using System;

namespace RoadGenerator.Core
{
    /// <summary>実際に作った角。距離は、道路の始点から中心線に沿って測る。</summary>
    public sealed class SolvedCorner
    {
        internal SolvedCorner(int index, Vec2 position, double turn)
        {
            Index = index;
            Position = position;
            Turn = turn;
        }

        /// <summary>元の角の並びでの番号。</summary>
        public int Index { get; }

        /// <summary>角の点の位置。</summary>
        public Vec2 Position { get; }

        /// <summary>曲がる角度。左へ曲がるとき正。</summary>
        public double Turn { get; }

        /// <summary>ほぼ真後ろへの折り返しか。曲がる角度を抑えて作る。</summary>
        public bool IsFolded => Math.Abs(Turn) > PlanSolver.SharpestTurn;

        /// <summary>半径。細かく直した角では、いちばん急な所の半径。曲線がなければ無限大。</summary>
        public double Radius { get; internal set; } = double.PositiveInfinity;

        /// <summary>この場所に入る、いちばん大きい半径。</summary>
        public double LargestRadius { get; internal set; } = double.PositiveInfinity;

        /// <summary>頼まれた半径。いつも最大にする角では無限大。</summary>
        public double RequestedRadius { get; internal set; } = double.PositiveInfinity;

        /// <summary>道路の内側がとがらない、最小の半径。</summary>
        public double SmallestRadius { get; internal set; }

        public double StartDistance { get; internal set; }

        public double MiddleDistance { get; internal set; }

        public double EndDistance { get; internal set; }

        public CornerIssue Issue { get; internal set; }

        /// <summary>角の点から、曲線の始まりまでの長さ。</summary>
        public double StartLength { get; internal set; }

        /// <summary>角の点から、前の制御点までの長さ。円弧では、近い曲線にしたときの値。</summary>
        public double StartHandle { get; internal set; }

        /// <summary>角の点から、後の制御点までの長さ。</summary>
        public double EndHandle { get; internal set; }

        /// <summary>角の点から、曲線の終わりまでの長さ。</summary>
        public double EndLength { get; internal set; }
    }
}
