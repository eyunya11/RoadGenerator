using System;

namespace RoadGenerator.Core
{
    /// <summary>道路の断面の線を、交差点の中のどこまで延ばすか。</summary>
    internal static class JunctionLines
    {
        private const double Tolerance = 1e-6;

        /// <summary>主の道路の線を、口から口まで通すか。</summary>
        public static bool RunThrough(JunctionOutline outline)
        {
            if (outline.Equipment.Control != JunctionControl.Stop
                || !(outline.Main is (JunctionArm first, JunctionArm second))
                || outline.Equipment.LayoutOf(first).Equipment.HasStopLine
                || outline.Equipment.LayoutOf(second).Equipment.HasStopLine)
            {
                return false;
            }

            return first.Road == second.Road
                ? first.Sign != second.Sign
                : first.Road.Type.Id == second.Road.Type.Id;
        }

        /// <summary>口から入った線が終わる距離。通り抜けない口だけで使う。</summary>
        public static double EndAt(JunctionOutline outline, JunctionArm mouth)
        {
            double distance = outline.MouthDistance(mouth);
            MouthLayout layout = outline.Equipment.LayoutOf(mouth);
            bool isMain = mouth == outline.Main?.First || mouth == outline.Main?.Second;
            bool continues = outline.Equipment.Control == JunctionControl.Signal
                || (outline.Equipment.Control == JunctionControl.Stop
                    && (!isMain || layout.Equipment.HasStopLine || layout.Equipment.HasCrosswalk));
            return continues && (distance - layout.StopLineEnd) * mouth.Sign > Tolerance ? layout.StopLineEnd : distance;
        }
    }
}
