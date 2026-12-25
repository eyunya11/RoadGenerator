using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace RoadGenerator.Core.Tests
{
    /// <summary>交差点のテストの共通部分。</summary>
    public abstract class JunctionFixture : NetworkFixture
    {
        protected const string Avenue = "city-avenue";
        protected const string Residential = "residential";
        protected const string Narrow = "rural-narrow";

        protected RoadIndex Index { get; private set; }

        /// <summary>今の道路網の交差点。</summary>
        protected IReadOnlyList<Junction> FindAll()
        {
            Index = new RoadIndex(Network, Types);
            return JunctionFinder.Find(Index, Network.Roads.Select(road => road.Id));
        }

        protected Junction FindOne()
        {
            IReadOnlyList<Junction> junctions = FindAll();
            Assert.That(junctions, Has.Count.EqualTo(1));
            return junctions[0];
        }

        /// <summary>原点を通る、まっすぐな道路。</summary>
        /// <param name="degrees">北から時計回りの向き。</param>
        protected int AddThrough(string type, double degrees, double length = 100) =>
            Add(type, At(degrees + 180, length), At(degrees, length));

        /// <summary>原点から出る、まっすぐな道路。</summary>
        protected int AddFrom(string type, double degrees, double length = 100) =>
            Add(type, (0, 0, 0), At(degrees, length));

        /// <summary>原点に端が集まる道路。同じ種類の2本でも、1本につなげない。</summary>
        protected int[] AddEnds(params (string Type, double Degrees)[] ends)
        {
            int[] ids = ends.Select((end, i) => AddFrom(i % 2 == 0 ? City : Rural, end.Degrees)).ToArray();
            for (int i = 0; i < ids.Length; i++)
            {
                Road(ids[i]).TypeId = ends[i].Type;
            }

            return ids;
        }

        protected static (double X, double Y, double Z) At(double degrees, double length)
        {
            double angle = degrees * Math.PI / 180;
            return (Math.Sin(angle) * length, 0, Math.Cos(angle) * length);
        }

        /// <summary>口の、原点からの距離。</summary>
        protected double FromOrigin(JunctionMouth mouth) =>
            Index.Shape(mouth.RoadId).Plan.PointAt(mouth.Distance).Position.Length;

        protected double[] MouthsOf(Junction junction, int road) =>
            junction.Mouths.Where(mouth => mouth.RoadId == road).Select(FromOrigin).ToArray();
    }
}
