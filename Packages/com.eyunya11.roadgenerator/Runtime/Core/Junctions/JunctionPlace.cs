using System.Collections.Generic;
using System.Linq;

namespace RoadGenerator.Core
{
    /// <summary>道路どうしが出会う1つの場所。十字の交わり、枝道の付け根、3本以上の端が集まる点。</summary>
    internal sealed class JunctionPlace
    {
        public JunctionPlace(int id, Vec3 position)
        {
            Ids = new List<int> { id };
            Position = position;
        }

        /// <summary>点か交わりの番号。ほとんど同じ場所にあるものは、1つの場所として扱う。小さい順。</summary>
        public List<int> Ids { get; }

        public Vec3 Position { get; private set; }

        public List<JunctionPass> Passes { get; } = new List<JunctionPass>();

        /// <summary>同じ道路の隣の場所。</summary>
        public IEnumerable<JunctionPlace> Neighbours =>
            Passes.SelectMany(pass => new[] { pass.Previous, pass.Next })
                .Where(pass => pass != null).Select(pass => pass.Place);

        /// <summary>ほとんど同じ場所にある、もう1つの場所を取り込む。</summary>
        public void Absorb(JunctionPlace other)
        {
            if (other.Ids[0] < Ids[0])
            {
                Position = other.Position;
            }

            Ids.AddRange(other.Ids);
            Ids.Sort();
            foreach (JunctionPass pass in other.Passes)
            {
                pass.Place = this;
                Passes.Add(pass);
            }
        }
    }
}
