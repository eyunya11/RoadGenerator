namespace RoadGenerator.Core
{
    /// <summary>交わっているのに、交わりとして記録していない所。</summary>
    public sealed class RoadOverlap
    {
        internal RoadOverlap(int firstRoadId, int secondRoadId, RoadMeeting meeting)
        {
            FirstRoadId = firstRoadId;
            SecondRoadId = secondRoadId;
            Meeting = meeting;
        }

        public int FirstRoadId { get; }

        /// <summary>自分自身と交わるときは <see cref="FirstRoadId"/> と同じ。</summary>
        public int SecondRoadId { get; }

        public RoadMeeting Meeting { get; }

        internal bool IsSamePair(int firstRoadId, int secondRoadId) =>
            (FirstRoadId == firstRoadId && SecondRoadId == secondRoadId)
            || (FirstRoadId == secondRoadId && SecondRoadId == firstRoadId);
    }
}
