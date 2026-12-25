namespace RoadGenerator.Core
{
    /// <summary>口に付ける設備。</summary>
    public sealed class MouthEquipment
    {
        public MouthEquipment(bool hasCrosswalk, bool hasStopLine, bool hasStopSign)
        {
            HasCrosswalk = hasCrosswalk;
            HasStopLine = hasStopLine;
            HasStopSign = hasStopSign;
        }

        public bool HasCrosswalk { get; }

        public bool HasStopLine { get; }

        /// <summary>「止まれ」の文字と標識。</summary>
        public bool HasStopSign { get; }
    }
}
