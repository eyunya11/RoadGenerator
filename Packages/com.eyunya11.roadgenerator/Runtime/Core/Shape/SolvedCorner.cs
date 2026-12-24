namespace RoadGenerator.Core
{
    /// <summary>実際に作った角。距離は、道路の始点から中心線に沿って測る。</summary>
    public sealed class SolvedCorner
    {
        internal SolvedCorner(int index, double turn)
        {
            Index = index;
            Turn = turn;
        }

        /// <summary>元の角の並びでの番号。</summary>
        public int Index { get; }

        /// <summary>曲がる角度。左へ曲がるとき正。</summary>
        public double Turn { get; }

        /// <summary>半径。曲線がなければ無限大。</summary>
        public double Radius { get; internal set; } = double.PositiveInfinity;

        /// <summary>この場所に入る、いちばん大きい半径。</summary>
        public double LargestRadius { get; internal set; } = double.PositiveInfinity;

        public double StartDistance { get; internal set; }

        public double MiddleDistance { get; internal set; }

        public double EndDistance { get; internal set; }

        public CornerIssue Issue { get; internal set; }
    }
}
