using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using RoadGenerator.Core;
using RoadGenerator.UnityRuntime;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TestTools;

namespace RoadGenerator.UnityEditorTools.Tests
{
    public class RoadTypeStoreTests
    {
        private const string Folder = "Assets/RoadTypeStoreTests";
        private const string Standard = "Packages/com.eyunya11.roadgenerator/Runtime/Unity/Standard/";
        private const string City = RoadTestScene.City;

        private RoadNetworkComponent _component;
        private string _oldFolder;

        [SetUp]
        public void SetUp()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            _oldFolder = RoadTypeStore.Folder;
            RoadTypeStore.Folder = Folder;
            _component = RoadTestScene.Show(RoadTestScene.TwoRoads());
        }

        [TearDown]
        public void TearDown()
        {
            RoadTypeStore.Folder = _oldFolder;
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            AssetDatabase.DeleteAsset(Folder);
        }

        [Test]
        public void Copy_MakesAListOfItsOwn([Values] bool usesTheStandardList)
        {
            if (usesTheStandardList)
            {
                _component.Types = AssetDatabase.LoadAssetAtPath<RoadTypeCatalog>(Standard + "RoadTypeCatalog.asset");
            }

            string[] files = StandardFiles();
            string before = JsonUtility.ToJson(_component.Network);
            Vector3 size = RoadTestScene.Size(_component, 0);

            RoadTypeAsset copy = RoadTypeStore.Copy(_component, City);

            Assert.That(AssetDatabase.GetAssetPath(_component.Types), Is.EqualTo(Folder + "/RoadTypeCatalog.asset"));
            Assert.That(_component.Types.Types, Has.Count.EqualTo(6));
            Assert.That(_component.Types.Types.Last(), Is.EqualTo(copy));
            Assert.That(copy.Type.Name, Is.EqualTo("街の2車線 のコピー"));
            Assert.That(_component.Types.Types.Select(asset => asset.Type.Id), Is.Unique);
            Assert.That(JsonUtility.ToJson(_component.Network), Is.EqualTo(before));
            Assert.That(RoadTestScene.Size(_component, 0), Is.EqualTo(size));
            Assert.That(StandardFiles(), Is.EqualTo(files));
        }

        [Test]
        public void Copy_UsesTheSameListAgain()
        {
            RoadTypeAsset first = RoadTypeStore.Copy(_component, City);
            RoadTypeAsset second = RoadTypeStore.Copy(_component, City);
            RoadTypeAsset third = RoadTypeStore.Copy(_component, second.Type.Id);
            RoadNetworkComponent other = RoadTestScene.Show(RoadTestScene.TwoRoads());
            RoadTypeStore.Copy(other, "residential");

            Assert.That(second.Type.Name, Is.EqualTo("街の2車線 のコピー 2"));
            Assert.That(third.Type.Name, Is.EqualTo("街の2車線 のコピー 3"));
            Assert.That(second.Type.Id, Is.Not.EqualTo(first.Type.Id));
            Assert.That(other.Types, Is.EqualTo(_component.Types));
            Assert.That(other.Types.Types, Has.Count.EqualTo(9));
        }

        [Test]
        public void Copy_KeepsUnsavedChanges()
        {
            RoadTypeAsset first = RoadTypeStore.Copy(_component, City);
            RoadTypeStore.Change(first, "幅", type => SetWidth(type, 5));
            RoadTypeAsset second = RoadTypeStore.Copy(_component, first.Type.Id);
            Assert.That(first.Type.Ground.Bands[0].Width, Is.EqualTo(5));
            Assert.That(second.Type.Ground.Bands[0].Width, Is.EqualTo(5));
            Assert.That(_component.Types.Types, Has.Count.EqualTo(7));
        }

        [Test]
        public void Copy_AddsToAnotherListOfTheUser()
        {
            AssetDatabase.CreateFolder("Assets", "RoadTypeStoreTests");
            var own = ScriptableObject.CreateInstance<RoadTypeCatalog>();
            own.Types.Add(CreateType("a/b:c", Folder + "/a.asset"));
            AssetDatabase.CreateAsset(own, Folder + "/Own.asset");
            _component.Types = own;

            RoadTypeAsset copy = RoadTypeStore.Copy(_component, "a/b:c");

            Assert.That(_component.Types, Is.EqualTo(own));
            Assert.That(own.Types, Has.Count.EqualTo(2));
            Assert.That(copy.Type.Name, Is.EqualTo("a/b:c のコピー"));
            Assert.That(AssetDatabase.GetAssetPath(copy), Does.StartWith(Folder + "/Types/"));
            Assert.That(File.Exists(Folder + "/RoadTypeCatalog.asset"), Is.False);
            Assert.That(RoadTypeStore.Copy(_component, "ない番号"), Is.Null);
        }

        [Test]
        public void CanEdit_IsOnlyForTheUsersTypes()
        {
            RoadTypeAsset copy = RoadTypeStore.Copy(_component, City);
            Assert.That(RoadTypeStore.CanEdit(copy), Is.True);

            RoadTypeAsset standard = _component.Types.Types[0];
            string before = JsonUtility.ToJson(standard.Type);
            Assert.That(RoadTypeStore.CanEdit(standard), Is.False);
            Assert.That(RoadTypeStore.Change(standard, "", type => SetWidth(type, 9)), Is.False);
            Assert.That(JsonUtility.ToJson(standard.Type), Is.EqualTo(before));
        }

        [Test]
        public void Change_RebuildsOnlyItsRoads()
        {
            RoadTypeAsset asset = UseCopyFor(_component, 0);
            Transform other = RoadTestScene.Roads(_component)[1];
            int otherId = _component.Network.Roads[1].Id;
            Transform untouched = RoadTestScene.Road(_component, otherId);
            float width = RoadTestScene.Size(_component, 0).z;

            Assert.That(RoadTypeStore.Change(asset, "幅", type => SetWidth(type, 5)), Is.True);

            Assert.That(RoadTestScene.Size(_component, 0).z, Is.EqualTo(width + 3).Within(1e-3f));
            Assert.That(RoadTestScene.Road(_component, otherId), Is.EqualTo(untouched));
        }

        [UnityTest]
        public IEnumerator Change_IsUndoneAtOnce()
        {
            var network = RoadTestScene.Network(City, new Vec3(0, 0, 0), new Vec3(40, 3, 0), new Vec3(80, 0, 0));
            _component.Network = network;
            RoadTypeAsset asset = UseCopyFor(_component, 0);
            RoadShape shape = _component.Index.Shape(network.Roads[0].Id);
            Vec3 at = shape.PointAt(42).Position;
            _component.AddRoad("rural-two-lane", new[] { at.ToVector3(), new Vector3(42, 0, 60) });
            RoadNode branch = _component.Network.Nodes.Single(node => node.OnRoadId != 0);
            RoadNetworkComponent second = RoadTestScene.Show(RoadTestScene.TwoRoads());
            second.Types = _component.Types;
            SetType(second, 1, asset.Type.Id);
            Undo.ClearAll();

            string[] before = Look(asset, second);
            Assert.That(RoadTypeStore.Change(asset, "速度と幅", type =>
            {
                type.DesignSpeed = 60;
                return SetWidth(type, 5);
            }), Is.True);
            string[] after = Look(asset, second);
            for (int i = 0; i < before.Length; i++)
            {
                Assert.That(after[i], Is.Not.EqualTo(before[i]), $"{i} 番目");
            }

            AssertAttached();
            Undo.PerformUndo();
            yield return null;
            Assert.That(Look(asset, second), Is.EqualTo(before));
            Undo.PerformRedo();
            yield return null;
            Assert.That(Look(asset, second), Is.EqualTo(after));
            Assert.That(branch.OnRoadId, Is.Not.Zero);
        }

        [Test]
        public void RefusedChange_RecordsNothing()
        {
            RoadTypeAsset asset = UseCopyFor(_component, 0);
            Undo.ClearAll();
            string before = JsonUtility.ToJson(asset.Type);

            Assert.That(RoadTypeStore.Change(asset, "断る", type => !SetWidth(type, 5)), Is.False);
            Assert.That(RoadTypeStore.Change(asset, "壊す", type => SetWidth(type, -1)), Is.False);
            Assert.That(RoadTypeStore.Change(asset, "同じ", type => SetWidth(type, 2)), Is.True);

            Assert.That(JsonUtility.ToJson(asset.Type), Is.EqualTo(before));
            Assert.That(Undo.GetCurrentGroupName(), Is.Empty);
        }

        [Test]
        public void Change_LeavesNewerNetworksAlone()
        {
            RoadTypeAsset asset = UseCopyFor(_component, 0);
            _component.Network.Version = RoadNetwork.CurrentVersion + 1;
            string before = JsonUtility.ToJson(_component.Network);

            Assert.That(RoadTypeStore.Change(asset, "速度", type =>
            {
                type.DesignSpeed = 60;
                return true;
            }), Is.True);
            Assert.That(JsonUtility.ToJson(_component.Network), Is.EqualTo(before));
        }

        [Test]
        public void Delete_LeavesTheRoads()
        {
            RoadTypeAsset asset = UseCopyFor(_component, 0);
            RoadNetworkComponent second = RoadTestScene.Show(RoadTestScene.TwoRoads());
            second.Types = _component.Types;
            SetType(second, 0, asset.Type.Id);
            SetType(second, 1, asset.Type.Id);
            string path = AssetDatabase.GetAssetPath(asset);
            Assert.That(RoadTypeStore.CountUses(asset.Type.Id), Is.EqualTo(3));

            RoadTypeStore.Delete(_component, asset);

            Assert.That(File.Exists(path), Is.False);
            Assert.That(_component.Types.Types, Has.Count.EqualTo(5));
            Assert.That(_component.Types.Types, Has.All.Not.Null);
            Assert.That(_component.Network.Roads, Has.Count.EqualTo(2));
            Assert.That(_component.Problems, Has.Count.EqualTo(1));
            Assert.That(RoadTestScene.Size(_component, 0).z, Is.EqualTo(4).Within(1e-3f));

            RoadTypeAsset standard = _component.Types.Types[0];
            RoadTypeStore.Delete(_component, standard);
            Assert.That(_component.Types.Types, Has.Count.EqualTo(5));
        }

        private static bool SetWidth(RoadType type, double width)
        {
            type.Ground.Bands[0].Width = width;
            return true;
        }

        private static RoadTypeAsset UseCopyFor(RoadNetworkComponent component, int road)
        {
            RoadTypeAsset asset = RoadTypeStore.Copy(component, City);
            SetType(component, road, asset.Type.Id);
            return asset;
        }

        private static void SetType(RoadNetworkComponent component, int road, string typeId) =>
            component.Edit(editor => editor.SetType(component.Network.Roads[road].Id, typeId));

        /// <summary>種類、枝道の端、2つの道路網の道路の幅。</summary>
        private string[] Look(RoadTypeAsset asset, RoadNetworkComponent second) => new[]
        {
            JsonUtility.ToJson(asset.Type),
            JsonUtility.ToJson(_component.Network.Nodes.Single(node => node.OnRoadId != 0)),
            RoadTestScene.Size(_component, 0).z.ToString("F3"),
            RoadTestScene.Size(second, 1).z.ToString("F3"),
        };

        private void AssertAttached()
        {
            RoadNode node = _component.Network.Nodes.Single(n => n.OnRoadId != 0);
            Vec3 place = _component.Index.Shape(node.OnRoadId).PointAt(node.OnRoadDistance).Position;
            Assert.That((place - node.Position).Length, Is.LessThan(1e-6));
        }

        private static string[] StandardFiles() => Directory.GetFiles(
            Path.GetFullPath(Standard), "*.asset", SearchOption.AllDirectories).Select(File.ReadAllText).ToArray();

        private static RoadTypeAsset CreateType(string id, string path)
        {
            var asset = ScriptableObject.CreateInstance<RoadTypeAsset>();
            asset.Type = StandardRoadTypes.All[1];
            asset.Type.Id = asset.Type.Name = id;
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }
    }
}
