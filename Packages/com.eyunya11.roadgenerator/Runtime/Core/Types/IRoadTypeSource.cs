namespace RoadGenerator.Core
{
    /// <summary>道路の種類を探す相手。</summary>
    public interface IRoadTypeSource
    {
        /// <returns>見つからなければ null。</returns>
        RoadType Find(string id);
    }
}
