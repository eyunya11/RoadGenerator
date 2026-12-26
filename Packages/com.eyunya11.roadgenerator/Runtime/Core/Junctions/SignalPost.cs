using System.Collections.Generic;
using System.Linq;

namespace RoadGenerator.Core
{
    /// <summary>信号の柱1本と、そこに付ける物。</summary>
    internal sealed class SignalPost
    {
        private readonly List<JunctionObject> _items = new List<JunctionObject>();
        private bool _isTall;

        public SignalPost(Vec3 position)
        {
            Position = position;
        }

        /// <summary>根元の位置。</summary>
        public Vec3 Position { get; }

        /// <param name="target">車が止まる所。</param>
        public void AddCar(Vec2 target, int mouth, SignalStyle style, bool isOld)
        {
            _isTall = true;
            bool isVertical = style == SignalStyle.Vertical;
            JunctionObjectKind kind = isOld
                ? isVertical ? JunctionObjectKind.OldCarSignalVertical : JunctionObjectKind.OldCarSignal
                : isVertical ? JunctionObjectKind.CarSignalVertical : JunctionObjectKind.CarSignal;
            Add(kind, target - Position.Plan, mouth);
        }

        /// <param name="target">横断歩道の、反対側の端。</param>
        public void AddWalk(Vec2 target, int mouth, bool isOld) => Add(
            isOld ? JunctionObjectKind.OldWalkSignal : JunctionObjectKind.WalkSignal, target - Position.Plan, mouth);

        public void AddButton(Vec2 facing) => Add(JunctionObjectKind.PushButton, facing, -1);

        /// <returns>柱、付けた物の順。何も付かなければ、柱も立てない。</returns>
        public IEnumerable<JunctionObject> Create()
        {
            if (_items.Count == 0)
            {
                return _items;
            }

            JunctionObjectKind kind = _isTall ? JunctionObjectKind.TallPost : JunctionObjectKind.ShortPost;
            return _items.Prepend(new JunctionObject(kind, Position, _items[0].Facing));
        }

        private void Add(JunctionObjectKind kind, Vec2 facing, int mouth) =>
            _items.Add(new JunctionObject(kind, Position, facing.Normalized(), mouth));
    }
}
