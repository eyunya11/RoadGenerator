using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using NUnit.Framework;

namespace RoadGenerator.Core.Tests
{
    /// <summary>道路網を編集するテストの共通部分。</summary>
    public abstract class NetworkFixture
    {
        protected const string City = "city-two-lane";
        protected const string Rural = "rural-two-lane";

        private static readonly JsonSerializerOptions Options = new JsonSerializerOptions { IncludeFields = true };

        protected IRoadTypeSource Types { get; set; } = new RoadTypeLibrary(StandardRoadTypes.All);

        protected RoadNetwork Network { get; private set; }

        protected RoadNetworkEditor Editor { get; private set; }

        [SetUp]
        public void CreateNetwork() => Use(new RoadNetwork());

        protected void Use(RoadNetwork network)
        {
            Network = network;
            Editor = new RoadNetworkEditor(network, Types);
        }

        protected int Add(string type, params (double X, double Y, double Z)[] points)
        {
            EditResult result = Editor.AddRoad(type, points.Select(p => new Vec3(p.X, p.Y, p.Z)).ToArray());
            Assert.That(result.Success, result.Error.ToString());
            return result.RoadId;
        }

        protected Road Road(int id) => Network.FindRoad(id);

        protected RoadNode Start(int road) => Network.FindNode(Road(road).StartNodeId);

        protected RoadNode End(int road) => Network.FindNode(Road(road).EndNodeId);

        protected RoadShape Shape(int road) => RoadShapeBuilder.Build(Network, Road(road), Types);

        /// <summary>道路の高さの点を置き換える。角と端は変えない。</summary>
        protected EditResult SetHeights(int road, params (double Distance, double Height)[] heights) =>
            Editor.Reshape(
                new Dictionary<int, Vec3>(),
                new Dictionary<int, RoadLine>
                {
                    [road] = new RoadLine(
                        Road(road).Corners,
                        heights.Select(h => new RoadHeight { Distance = h.Distance, Height = h.Height }).ToArray()),
                });

        protected static string ToJson(RoadNetwork network) => JsonSerializer.Serialize(network, Options);

        /// <summary>操作が断られ、道路網が何も変わらないことを確かめる。</summary>
        protected void AssertRefused(EditError error, Func<EditResult> edit)
        {
            string before = ToJson(Network);
            Assert.That(edit().Error, Is.EqualTo(error));
            Assert.That(ToJson(Network), Is.EqualTo(before));
        }

        protected static void AssertNear(Vec3 actual, Vec3 expected, double within = 1e-6) =>
            Assert.That((actual - expected).Length, Is.LessThanOrEqualTo(within), $"{actual} は {expected} のはず");

        /// <summary>枝道の端が、付いている道路の上にあるか。</summary>
        protected void AssertAttached(RoadNode node)
        {
            Assert.That(node.OnRoadId, Is.Not.Zero);
            AssertNear(node.Position, Shape(node.OnRoadId).PointAt(node.OnRoadDistance).Position);
        }
    }
}
