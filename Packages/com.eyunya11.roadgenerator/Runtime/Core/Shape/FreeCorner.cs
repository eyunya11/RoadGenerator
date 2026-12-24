namespace RoadGenerator.Core
{
    /// <summary>角を、制御点で細かく直す形に切り替える。</summary>
    public static class FreeCorner
    {
        /// <summary>いまの形に近い制御点から始める。</summary>
        public static void Begin(RoadCorner corner, SolvedCorner solved)
        {
            if (corner.Mode == CornerMode.Free)
            {
                return;
            }

            corner.ModeBeforeFree = corner.Mode;
            corner.Mode = CornerMode.Free;
            corner.StartLength = solved.StartLength;
            corner.StartHandle = solved.StartHandle;
            corner.EndHandle = solved.EndHandle;
            corner.EndLength = solved.EndLength;
        }

        /// <summary>細かく直す前の決め方に戻す。</summary>
        public static void End(RoadCorner corner)
        {
            if (corner.Mode == CornerMode.Free)
            {
                corner.Mode = corner.ModeBeforeFree;
            }
        }
    }
}
