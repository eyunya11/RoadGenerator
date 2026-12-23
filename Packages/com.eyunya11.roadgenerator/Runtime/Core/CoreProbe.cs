namespace RoadGenerator.Core
{
    /// <summary>接続確認用の仮の型。最初の機能を作るときに消す。</summary>
    public static class CoreProbe
    {
        public static string AssemblyName => typeof(CoreProbe).Assembly.GetName().Name;
    }
}
