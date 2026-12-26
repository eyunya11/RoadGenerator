using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace RoadGenerator.Core.Tests
{
    /// <summary>信号のテストの共通部分。</summary>
    public abstract class SignalFixture : JunctionFixture
    {
        /// <summary>始点から終点への一方通行。両側に歩道がある。</summary>
        protected const string OneWay = "one-way";

        /// <summary>車道の幅が26 mの道路。</summary>
        protected const string Wide = "wide";

        /// <summary>始点から終点へ2車線、反対へ1車線の道路。</summary>
        protected const string Uneven = "uneven";

        [SetUp]
        public void AddTypes()
        {
            Types = new RoadTypeLibrary(StandardRoadTypes.All.Concat(new[]
            {
                Create(OneWay, Lane(3.5, LaneDirection.Forward)),
                Create(
                    Uneven, Lane(3, LaneDirection.Forward), Lane(3, LaneDirection.Forward),
                    Lane(3, LaneDirection.Backward)),
                Create(
                    Wide, Lane(6.25, LaneDirection.Forward), Lane(6.25, LaneDirection.Forward),
                    Lane(6.25, LaneDirection.Backward), Lane(6.25, LaneDirection.Backward)),
            }).ToArray());
            Use(Network);
        }

        /// <summary>種類を信号に決めた、1つだけの交差点。</summary>
        protected Junction Signal(SignalEdit edit = null)
        {
            int place = FindOne().Id;
            Assert.That(Editor.SetJunctionControl(place, JunctionControl.Signal).Success);
            Assert.That(Editor.SetSignal(place, edit ?? new SignalEdit()).Success);
            return FindOne();
        }

        protected static int[] MouthsOn(Junction junction, params int[] roads) =>
            Enumerable.Range(0, junction.Mouths.Count).Where(i => roads.Contains(junction.Mouths[i].RoadId)).ToArray();

        /// <summary>同じ色が続く長さ。始めから順。</summary>
        protected static List<(SignalLight Light, double Seconds)> Runs(
            Func<double, SignalLight> lightAt, double length, double step = 0.5)
        {
            var runs = new List<(SignalLight Light, double Seconds)>();
            for (int i = 0; i * step < length; i++)
            {
                SignalLight light = lightAt(i * step);
                if (runs.Count > 0 && runs[^1].Light == light)
                {
                    runs[^1] = (light, runs[^1].Seconds + step);
                }
                else
                {
                    runs.Add((light, step));
                }
            }

            return runs;
        }

        private static RoadType Create(string id, params SectionBand[] lanes)
        {
            var type = new RoadType { Id = id, Name = id, DesignSpeed = 40 };
            type.Ground.Bands.Add(Band(BandKind.Sidewalk, 2));
            type.Ground.Bands.Add(Band(BandKind.Shoulder, 0.5));
            type.Ground.Bands.AddRange(lanes);
            type.Ground.Bands.Add(Band(BandKind.Shoulder, 0.5));
            type.Ground.Bands.Add(Band(BandKind.Sidewalk, 2));
            return type;
        }

        private static SectionBand Band(BandKind kind, double width) => new SectionBand { Kind = kind, Width = width };

        private static SectionBand Lane(double width, LaneDirection direction) =>
            new SectionBand { Kind = BandKind.Lane, Width = width, Direction = direction };
    }
}
