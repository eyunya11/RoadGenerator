using System;
using System.Linq;

namespace RoadGenerator.Core
{
    /// <summary>設計速度ごとの目安。出典は道路構造令の15条、20条、22条。</summary>
    public sealed class DesignStandard
    {
        private static readonly DesignStandard[] All =
        {
            new DesignStandard(20, 15, 0.09, 20, 100, 100),
            new DesignStandard(30, 30, 0.08, 25, 250, 250),
            new DesignStandard(40, 60, 0.07, 35, 450, 450),
            new DesignStandard(50, 100, 0.06, 40, 800, 700),
            new DesignStandard(60, 150, 0.05, 50, 1400, 1000),
        };

        private DesignStandard(
            int speed, double minRadius, double maxGrade, double minVerticalLength, double crestRadius, double sagRadius)
        {
            Speed = speed;
            MinRadius = minRadius;
            MaxGrade = maxGrade;
            MinVerticalLength = minVerticalLength;
            CrestRadius = crestRadius;
            SagRadius = sagRadius;
        }

        public int Speed { get; }

        public double MinRadius { get; }

        public double MaxGrade { get; }

        /// <summary>勾配が変わる所を滑らかにする、最小の長さ。</summary>
        public double MinVerticalLength { get; }

        /// <summary>山なりの所の、最小の半径。</summary>
        public double CrestRadius { get; }

        /// <summary>くぼみの所の、最小の半径。</summary>
        public double SagRadius { get; }

        /// <summary>勾配が変わる所を滑らかにする長さ。</summary>
        /// <param name="change">後の勾配から前の勾配を引いたもの。</param>
        internal double VerticalLength(double change) =>
            Math.Max(MinVerticalLength, (change < 0 ? CrestRadius : SagRadius) * Math.Abs(change));

        public static bool IsSupported(int speed) => All.Any(standard => standard.Speed == speed);

        public static DesignStandard For(int speed) =>
            All.FirstOrDefault(standard => standard.Speed == speed)
            ?? throw new ArgumentOutOfRangeException(nameof(speed), speed, "使える設計速度は 20、30、40、50、60 km/h。");
    }
}
