using System;
using System.Collections.Generic;
using System.Linq;

namespace RoadGenerator.Core
{
    /// <summary>マウスが指している所と、引く途中の状態。</summary>
    public sealed class SnapQuery
    {
        /// <summary>マウスから奥へ伸びる光線。</summary>
        public Ray3 Ray { get; set; }

        /// <summary>光線が地面に当たった位置。</summary>
        public Vec3 Ground { get; set; }

        /// <summary>地面からの上げ下げ。道路に吸い付いたときは使わない。</summary>
        public double HeightOffset { get; set; }

        /// <summary>吸い付く距離の目安（m）。<see cref="Ground"/> の所で、画面での距離がいつも同じになるように決める。</summary>
        public double Reach { get; set; }

        /// <summary>遠くのものも同じ大きさに見える画面か。</summary>
        public bool IsOrthographic { get; set; }

        /// <summary>吸い付きを止めるか。</summary>
        public bool IsFree { get; set; }

        /// <summary>使わない吸い付き。</summary>
        public IReadOnlyCollection<SnapKind> Off { get; set; } = Array.Empty<SnapKind>();

        /// <summary>もう置いた点。</summary>
        public IReadOnlyList<Vec3> Points { get; set; } = Array.Empty<Vec3>();

        /// <summary>道路から引き始めたときの、その道路の向き。</summary>
        public Vec2? StartDirection { get; set; }

        internal bool IsOn(SnapKind kind) => !Off.Contains(kind);

        /// <summary>光線の始点からの距離に合わせた、吸い付く距離。近いものほど大きく見えるので、短くする。</summary>
        internal double ReachAt(double rayDistance)
        {
            double toGround = Ray.DistanceTo(Ground);
            return IsOrthographic || toGround <= 0 ? Reach : Reach * rayDistance / toGround;
        }
    }
}
