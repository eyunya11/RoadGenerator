namespace RoadGenerator.Core
{
    /// <summary>角が、前後の区間から欲しい長さと、実際にもらった長さ。</summary>
    internal sealed class LegDemand
    {
        public LegDemand(double before, double after, bool symmetric)
        {
            WantedBefore = before;
            WantedAfter = after;
            IsSymmetric = symmetric;
        }

        /// <summary>前の区間から欲しい長さ。無限大なら、残りをすべて使う。</summary>
        public double WantedBefore { get; }

        public double WantedAfter { get; }

        /// <summary>前後を同じ長さにそろえるか。</summary>
        public bool IsSymmetric { get; }

        public double Before { get; private set; }

        public double After { get; private set; }

        /// <summary>前の区間から、もっと欲しいか。</summary>
        public bool WantsBefore => Before < WantedBefore;

        public bool WantsAfter => After < WantedAfter;

        public void Give(double before, double after)
        {
            Before = before < WantedBefore ? before : WantedBefore;
            After = after < WantedAfter ? after : WantedAfter;
            if (IsSymmetric)
            {
                Before = After = Before < After ? Before : After;
            }
        }
    }
}
