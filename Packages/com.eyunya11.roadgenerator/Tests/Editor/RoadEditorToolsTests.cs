using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using RoadGenerator.Core;
using RoadGenerator.UnityRuntime;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace RoadGenerator.UnityEditorTools.Tests
{
    public class RoadEditorToolsTests
    {
        private const string ScenePath = "Assets/RoadEditorToolsTests.unity";
        private const string OtherScenePath = "Assets/RoadEditorToolsTests2.unity";
        private const string PrefabPath = "Assets/RoadEditorToolsTests.prefab";

        [SetUp]
        public void SetUp() => EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        [TearDown]
        public void TearDown()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            AssetDatabase.DeleteAsset(ScenePath);
            AssetDatabase.DeleteAsset(OtherScenePath);
            AssetDatabase.DeleteAsset(PrefabPath);
        }

        [Test]
        public void Menu_CreatesANetworkReadyToUse()
        {
            Undo.IncrementCurrentGroup();
            GameObject created = RoadNetworkMenu.Create(null);
            var component = created.GetComponent<RoadNetworkComponent>();

            Assert.That(component.Types.Types, Has.Count.EqualTo(5));
            Assert.That(component.Materials, Is.EqualTo(RoadTestScene.Materials));
            Assert.That(component.Objects.For(RoadObjectKind.StreetTree), Is.Not.Null);
            Assert.That(Selection.activeGameObject, Is.EqualTo(created));

            Undo.PerformUndo();
            Assert.That(created == null, Is.True);
        }

        [Test]
        public void Menu_PutsTheNetworkUnderTheSelectedObject()
        {
            var parent = new GameObject("Parent");
            GameObject created = RoadNetworkMenu.Create(parent);

            Assert.That(created.transform.parent, Is.EqualTo(parent.transform));
        }

        [Test]
        public void QualityPreset_CanBeUndone()
        {
            RoadNetworkComponent component = RoadTestScene.Show(RoadTestScene.TwoRoads());
            Undo.IncrementCurrentGroup();
            RoadNetworkComponentEditor.SetQuality(component, MeshQuality.Simple);
            Assert.That(component.Quality.CurveError, Is.EqualTo(0.05));
            Assert.That(component.Quality.Crown, Is.False);

            Undo.PerformUndo();
            Assert.That(component.Quality.CurveError, Is.EqualTo(0.02));
            Assert.That(component.Quality.Crown, Is.True);
        }

        [Test]
        public void Inspector_ShowsTheProblems()
        {
            RoadNetwork network = RoadTestScene.TwoRoads();
            network.Roads[1].TypeId = "unknown";
            RoadNetworkComponent component = RoadTestScene.Show(network);
            Editor editor = Editor.CreateEditor(component);
            VisualElement root = editor.CreateInspectorGUI();
            string[] messages = root.Query<HelpBox>().ToList()
                .Where(box => box.style.display.value != DisplayStyle.None).Select(box => box.text).ToArray();
            Object.DestroyImmediate(editor);

            Assert.That(root.Query<Label>().ToList().Select(label => label.text), Has.Some.Contains("2"));
            Assert.That(messages.Single(), Does.Contain(ProblemText.For(component.Problems.Single())));
        }

        /// <summary>モデルの組がない頃のシーンで、使っている種類の街路樹が、あとからオンになっている。</summary>
        [Test]
        public void Inspector_FillsTheMissingModels()
        {
            RoadNetworkComponent component = RoadTestScene.Show(RoadTestScene.TwoRoads());
            Assert.That(IsOffered(component), Is.False, "置く物がない");
            var types = ScriptableObject.CreateInstance<RoadTypeCatalog>();
            foreach (RoadType type in StandardRoadTypes.All)
            {
                var asset = ScriptableObject.CreateInstance<RoadTypeAsset>();
                asset.Type = type;
                asset.Type.StreetTree.IsOn = true;
                types.Types.Add(asset);
            }

            component.Types = types;
            Assert.That(IsOffered(component));

            RoadNetworkComponentEditor.FillObjects(component);
            Assert.That(component.Objects, Is.Not.Null);
            Assert.That(IsOffered(component), Is.False);
            Undo.PerformUndo();
            Assert.That(component.Objects, Is.Null);

        }

        [Test]
        public void Inspector_OffersModelsForSignals()
        {
            RoadNetwork network = RoadTestScene.TwoRoads();
            RoadNetworkComponent component = RoadTestScene.Show(network);
            component.Edit(editor => editor.AddCrosswalk(network.Roads[0].Id, 40));
            Assert.That(IsOffered(component), Is.False);
            component.Edit(editor => editor.SetCrosswalkButton(network.Crosswalks[0].Id, true));
            Assert.That(IsOffered(component), "押しボタン");

            component.Edit(editor => editor.RemoveCrosswalk(network.Crosswalks[0].Id));
            Assert.That(IsOffered(component), Is.False);
            component.AddRoad(RoadTestScene.City, new[] { new Vector3(40, 0, -50), new Vector3(40, 0, 50) });
            Assert.That(IsOffered(component), "信号の交差点");
        }

        [Test]
        public void NewerScene_IsNotOverwritten()
        {
            SaveScene();
            string before = File.ReadAllText(ScenePath).Replace(
                "Version: 1\n", $"Version: {RoadNetwork.CurrentVersion + 1}\n");
            File.WriteAllText(ScenePath, before);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            AssetDatabase.ImportAsset(ScenePath, ImportAssetOptions.ForceUpdate);
            Scene scene = EditorSceneManager.OpenScene(ScenePath);
            new GameObject("Added");
            EditorSceneManager.MarkSceneDirty(scene);
            LogAssert.Expect(LogType.Error, new Regex("新しい版"));

            Assert.That(EditorSceneManager.SaveScene(scene), Is.False);
            Assert.That(File.ReadAllText(ScenePath), Is.EqualTo(before));

            // 名前を付けて保存しても、知らないデータが欠けたファイルができてしまう。
            LogAssert.Expect(LogType.Error, new Regex("新しい版"));
            Assert.That(EditorSceneManager.SaveScene(scene, OtherScenePath), Is.False);
            Assert.That(File.Exists(OtherScenePath), Is.False);
        }

        [Test]
        public void HeightsOfARoad_AreSavedAndShownAgain()
        {
            RoadNetwork network = RoadTestScene.TwoRoads();
            Road road = network.Roads[0];
            new RoadNetworkEditor(network, new RoadTypeLibrary(StandardRoadTypes.All)).Reshape(
                new Dictionary<int, Vec3>(),
                new Dictionary<int, RoadLine>
                {
                    [road.Id] = new RoadLine(road.Corners, new[] { new RoadHeight { Distance = 40, Height = 4 } }),
                });
            float height = RoadTestScene.Size(RoadTestScene.Show(network), 0).y;
            Assert.That(height, Is.GreaterThan(2));
            Assert.That(EditorSceneManager.SaveScene(SceneManager.GetActiveScene(), ScenePath), Is.True);

            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            EditorSceneManager.OpenScene(ScenePath);
            var component = Object.FindFirstObjectByType<RoadNetworkComponent>();

            Assert.That(component.Network.Version, Is.EqualTo(2));
            Assert.That(component.Network.Roads[0].Heights.Single().Height, Is.EqualTo(4));
            Assert.That(RoadTestScene.Size(component, 0).y, Is.EqualTo(height).Within(1e-3));
        }

        [Test]
        public void CurrentScene_IsSavedAsUsual()
        {
            SaveScene();
            Scene scene = SceneManager.GetActiveScene();
            new GameObject("Added");

            Assert.That(EditorSceneManager.SaveScene(scene), Is.True);
            Assert.That(File.ReadAllText(ScenePath), Does.Contain("Added"));
        }

        [Test]
        public void Menu_PutsTheNetworkInTheOpenPrefab()
        {
            GameObject source = new GameObject("Prefab");
            PrefabUtility.SaveAsPrefabAsset(source, PrefabPath);
            PrefabStage stage = PrefabStageUtility.OpenPrefab(PrefabPath);
            GameObject created = RoadNetworkMenu.Create(null);
            bool isInPrefab = created.scene == stage.scene;
            stage.ClearDirtiness();
            StageUtility.GoToMainStage();

            Assert.That(isInPrefab, Is.True);
        }

        private static void SaveScene()
        {
            RoadTestScene.Show(RoadTestScene.TwoRoads());
            Assert.That(EditorSceneManager.SaveScene(SceneManager.GetActiveScene(), ScenePath), Is.True);
        }

        /// <summary>設定画面が、付属のモデルを入れるボタンを見せているか。</summary>
        private static bool IsOffered(RoadNetworkComponent component)
        {
            Editor editor = Editor.CreateEditor(component);
            VisualElement root = editor.CreateInspectorGUI();
            Object.DestroyImmediate(editor);
            return root.Q("NoModels").style.display.value != DisplayStyle.None;
        }
    }
}
