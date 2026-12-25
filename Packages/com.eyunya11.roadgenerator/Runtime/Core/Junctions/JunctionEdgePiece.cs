namespace RoadGenerator.Core
{
    /// <summary>交差点の外周のうち、1本の道路の車道の縁に沿う部分。交差点の中を右に見て進む。</summary>
    internal sealed class JunctionEdgePiece
    {
        public JunctionEdgePiece(JunctionRoad road, int side, double start, double end)
        {
            Road = road;
            Side = side;
            Start = NearStart = start;
            End = NearEnd = end;
        }

        public JunctionRoad Road { get; }

        /// <summary>左の縁なら1、右なら-1。左の縁は距離が増える向きに、右の縁は減る向きに進む。</summary>
        public int Side { get; }

        /// <summary>道路に沿った距離。</summary>
        public double Start { get; set; }

        public double End { get; set; }

        /// <summary>縁の交点を探すとき、先に調べる範囲。隣の場所を越えない。</summary>
        public double NearStart { get; set; }

        public double NearEnd { get; set; }

        /// <summary>進む向きに測った長さ。戻るときは負。</summary>
        public double Length => (End - Start) * Side;

        public Vec2 At(double distance) => Road.EdgeAt(Side, distance);

        public Vec2 DirectionAt(double distance) => Road.Shape.Plan.PointAt(distance).Direction * Side;
    }
}
