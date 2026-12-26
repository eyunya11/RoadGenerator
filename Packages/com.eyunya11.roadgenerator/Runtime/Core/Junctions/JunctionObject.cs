namespace RoadGenerator.Core
{
    /// <summary>交差点や、押しボタン式の横断歩道に置いた物の1つ。</summary>
    public sealed class JunctionObject
    {
        internal JunctionObject(JunctionObjectKind kind, Vec3 position, Vec2 facing, int mouth = -1)
        {
            Kind = kind;
            Position = position;
            Facing = facing;
            Mouth = mouth;
        }

        public JunctionObjectKind Kind { get; }

        /// <summary>道路網から見た、根元の位置。灯器と押しボタンでは、付いている柱の根元。</summary>
        public Vec3 Position { get; }

        /// <summary>上から見た、表の向き。長さは1。</summary>
        public Vec2 Facing { get; }

        /// <summary>
        /// どの口の色を見せる灯器か。<see cref="Junction.Mouths"/> の順。途中の横断歩道では0。灯器でなければ-1。
        /// </summary>
        public int Mouth { get; }
    }
}
