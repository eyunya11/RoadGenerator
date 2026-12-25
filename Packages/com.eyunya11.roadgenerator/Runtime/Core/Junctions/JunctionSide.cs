using System.Collections.Generic;

namespace RoadGenerator.Core
{
    /// <summary>口から次の口までの、車道の外周。</summary>
    internal sealed class JunctionSide
    {
        public JunctionSide(JunctionArm start)
        {
            Start = start;
        }

        public JunctionArm Start { get; }

        public JunctionArm End { get; set; }

        /// <summary>道路の縁に沿う部分。進む順。</summary>
        public List<JunctionEdgePiece> Pieces { get; } = new List<JunctionEdgePiece>();

        /// <summary>同じ番号の部分と、次の部分の間。</summary>
        public List<JunctionBend> Bends { get; } = new List<JunctionBend>();
    }
}
