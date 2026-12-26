using System.Collections.Generic;

namespace RoadGenerator.Core
{
    /// <summary>端どうしがつながる主の道路の、間の曲線。</summary>
    internal sealed class JunctionMainCurve
    {
        public JunctionMainCurve(double leave, double arrive, IReadOnlyList<(Vec2 Left, Vec2 Right)> rows)
        {
            Leave = leave;
            Arrive = arrive;
            Rows = rows;
        }

        /// <summary>曲線に入る所の、1本目の道路に沿った距離。</summary>
        public double Leave { get; }

        /// <summary>曲線が終わる所の、2本目の道路に沿った距離。</summary>
        public double Arrive { get; }

        /// <summary>車道の左右の縁。進む順。</summary>
        public IReadOnlyList<(Vec2 Left, Vec2 Right)> Rows { get; }
    }
}
