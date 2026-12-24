using System.Linq;
using NUnit.Framework;
using RoadGenerator.Core;
using RoadGenerator.UnityRuntime;
using UnityEngine;

namespace RoadGenerator.UnityEditorTools.Tests
{
    public class RoadMeshConverterTests
    {
        private RoadMeshChunk _chunk;
        private Mesh _mesh;

        [SetUp]
        public void SetUp()
        {
            var types = new RoadTypeLibrary(StandardRoadTypes.All);
            var network = new RoadNetwork();
            new RoadNetworkEditor(network, types).AddRoad(
                "city-two-lane", new[] { new Vec3(0, 0, 0), new Vec3(70, 1, 0), new Vec3(70, 2, 70) });
            Road road = network.Roads[0];
            RoadShape shape = RoadShapeBuilder.Build(network, road, types);
            _chunk = RoadMeshBuilder.Build(shape, types.Find(road.TypeId), road.Ranges, MeshQuality.Realistic).Chunks[0];
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(_mesh);

        [Test]
        public void DisplayMesh_HasOneSubMeshForEachPart()
        {
            _mesh = RoadMeshConverter.ToMesh(_chunk, true);

            Assert.That(_mesh.subMeshCount, Is.EqualTo(_chunk.Parts.Count));
            Assert.That(_mesh.vertexCount, Is.EqualTo(_chunk.Parts.Sum(part => part.Positions.Length / 3)));
            Vector3[] vertices = _mesh.vertices;
            Vector3[] normals = _mesh.normals;
            Vector2[] uvs = _mesh.uv;
            for (int i = 0; i < _chunk.Parts.Count; i++)
            {
                RoadMeshPart part = _chunk.Parts[i];
                int[] indices = _mesh.GetIndices(i);
                Assert.That(indices, Has.Length.EqualTo(part.Indices.Length));
                for (int k = 0; k < indices.Length; k++)
                {
                    int source = part.Indices[k];
                    Assert.That(vertices[indices[k]], Is.EqualTo(new Vector3(
                        part.Positions[3 * source], part.Positions[3 * source + 1], part.Positions[3 * source + 2])));
                    Assert.That(normals[indices[k]], Is.EqualTo(new Vector3(
                        part.Normals[3 * source], part.Normals[3 * source + 1], part.Normals[3 * source + 2])));
                    Assert.That(uvs[indices[k]], Is.EqualTo(
                        new Vector2(part.Uvs[2 * source], part.Uvs[2 * source + 1])));
                }
            }
        }

        [TestCase(true)]
        [TestCase(false)]
        public void Bounds_FitTheVertices(bool isForDisplay)
        {
            _mesh = RoadMeshConverter.ToMesh(_chunk, isForDisplay);
            var expected = new Bounds(_mesh.vertices[0], Vector3.zero);
            foreach (Vector3 vertex in _mesh.vertices)
            {
                expected.Encapsulate(vertex);
            }

            Assert.That((_mesh.bounds.min - expected.min).magnitude, Is.LessThan(1e-3f));
            Assert.That((_mesh.bounds.max - expected.max).magnitude, Is.LessThan(1e-3f));
        }

        [Test]
        public void OnlyTheDisplayMesh_HasTangents()
        {
            _mesh = RoadMeshConverter.ToMesh(_chunk, true);
            Assert.That(_mesh.tangents, Has.Length.EqualTo(_mesh.vertexCount));
        }

        [Test]
        public void CollisionMesh_IsOnePiece()
        {
            _mesh = RoadMeshConverter.ToMesh(_chunk, false);

            Assert.That(_mesh.subMeshCount, Is.EqualTo(1));
            Assert.That(_mesh.GetIndexCount(0), Is.EqualTo(_chunk.Parts.Sum(part => part.Indices.Length)));
            Assert.That(_mesh.tangents, Is.Empty);
        }

        [Test]
        public void Positions_AreConvertedBothWays()
        {
            Assert.That(new Vec3(1, 2, 3).ToVector3(), Is.EqualTo(new Vector3(1, 2, 3)));
            Vec3 back = new Vector3(1, 2, 3).ToVec3();
            Assert.That((back - new Vec3(1, 2, 3)).Length, Is.Zero);
        }
    }
}
