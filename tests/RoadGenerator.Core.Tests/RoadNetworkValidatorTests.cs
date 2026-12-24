using System.Linq;
using NUnit.Framework;

namespace RoadGenerator.Core.Tests
{
    public class RoadNetworkValidatorTests
    {
        private static readonly RoadTypeLibrary Types = new RoadTypeLibrary(StandardRoadTypes.All);

        [Test]
        public void GoodNetwork_HasNoProblems()
        {
            Assert.That(RoadNetworkValidator.Validate(Create(), Types), Is.Empty);
        }

        [Test]
        public void NewerVersion_IsReported()
        {
            RoadNetwork network = Create();
            network.Version = RoadNetwork.CurrentVersion + 1;

            Assert.That(Kinds(network), Is.EqualTo(new[] { NetworkProblemKind.NewerVersion }));
        }

        [Test]
        public void MissingType_IsReported_AndDrawnFourMetresWide()
        {
            RoadNetwork network = Create();
            Road road = network.Roads[0];
            road.TypeId = "gone";
            NetworkProblem problem = RoadNetworkValidator.Validate(network, Types).Single();
            RoadShape shape = RoadShapeBuilder.Build(network, road, Types);
            RoadMesh mesh = RoadMeshBuilder.Build(shape, Types.Find("gone"), road.Ranges, MeshQuality.Simple);

            Assert.That(problem.Kind, Is.EqualTo(NetworkProblemKind.MissingType));
            Assert.That(problem.RoadId, Is.EqualTo(road.Id));
            Assert.That(road.TypeId, Is.EqualTo("gone"));
            Assert.That(MeshAssert.TopArea(mesh), Is.EqualTo(400).Within(0.01));
        }

        [Test]
        public void MissingNode_IsReported()
        {
            RoadNetwork network = Create();
            network.Roads[0].EndNodeId = 99;
            NetworkProblem problem = RoadNetworkValidator.Validate(network, Types).Single();

            Assert.That(problem.Kind, Is.EqualTo(NetworkProblemKind.MissingNode));
            Assert.That(problem.RoadId, Is.EqualTo(network.Roads[0].Id));
            Assert.That(problem.NodeId, Is.EqualTo(99));
        }

        [Test]
        public void InvalidNumbers_AreReported()
        {
            RoadNetwork network = Create();
            network.Nodes[0].Position.Y = double.NaN;
            network.Roads[0].Corners.Add(new RoadCorner { Radius = double.PositiveInfinity });
            network.Roads[0].Ranges.Add(new RoadRange { Start = double.NaN });
            network.Roads[0].Heights.Add(new RoadHeight { Height = double.NaN });

            Assert.That(Kinds(network), Is.All.EqualTo(NetworkProblemKind.InvalidNumber));
            Assert.That(Kinds(network), Has.Length.EqualTo(4));
            Assert.That(RoadShapeBuilder.Build(network, network.Roads[0], Types), Is.Null);
        }

        [Test]
        public void TwoRoadsWithOneId_AreReportedOnce()
        {
            RoadNetwork network = Create();
            network.Roads.Add(network.Roads[0].Clone());
            NetworkProblem problem = RoadNetworkValidator.Validate(network, Types).Single();

            Assert.That(problem.Kind, Is.EqualTo(NetworkProblemKind.DuplicateId));
            Assert.That(problem.RoadId, Is.EqualTo(network.Roads[0].Id));
            Assert.That(problem.NodeId, Is.Zero);
        }

        [Test]
        public void NodeAndRoadWithOneId_AreReportedOnce()
        {
            RoadNetwork network = Create();
            network.Roads[0].Id = network.Nodes[0].Id;
            NetworkProblem problem = RoadNetworkValidator.Validate(network, Types).Single();

            Assert.That(problem.Kind, Is.EqualTo(NetworkProblemKind.DuplicateId));
            Assert.That(problem.RoadId, Is.EqualTo(network.Roads[0].Id));
            Assert.That(problem.NodeId, Is.EqualTo(network.Nodes[0].Id));
        }

        [Test]
        public void NodeOnAMissingRoad_IsReported()
        {
            RoadNetwork network = Create();
            network.Nodes[1].OnRoadId = 99;
            NetworkProblem problem = RoadNetworkValidator.Validate(network, Types).Single();

            Assert.That(problem.Kind, Is.EqualTo(NetworkProblemKind.MissingHostRoad));
            Assert.That(problem.NodeId, Is.EqualTo(network.Nodes[1].Id));
        }

        private static NetworkProblemKind[] Kinds(RoadNetwork network) =>
            RoadNetworkValidator.Validate(network, Types).Select(p => p.Kind).ToArray();

        private static RoadNetwork Create()
        {
            var network = new RoadNetwork();
            new RoadNetworkEditor(network, Types).AddRoad(
                "residential", new[] { new Vec3(0, 0, 0), new Vec3(100, 0, 0) });
            return network;
        }
    }
}
