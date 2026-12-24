using System.Linq;
using NUnit.Framework;
using RoadGenerator.Core;
using RoadGenerator.UnityRuntime;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UIElements;

namespace RoadGenerator.UnityEditorTools.Tests
{
    public class RoadDrawingOverlayTests
    {
        private RoadNetworkComponent _component;
        private RoadTypeCatalog _catalog;

        [SetUp]
        public void SetUp()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RoadDrawingSettings.instance.Reset();
            _component = RoadTestScene.Show(new RoadNetwork());
            _catalog = ScriptableObject.CreateInstance<RoadTypeCatalog>();
            _catalog.Types.Add(null);
            foreach (RoadType type in StandardRoadTypes.All)
            {
                var asset = ScriptableObject.CreateInstance<RoadTypeAsset>();
                asset.Type = type;
                _catalog.Types.Add(asset);
            }
        }

        [TearDown]
        public void TearDown()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RoadDrawingSettings.instance.Reset();
        }

        [Test]
        public void TypeField_ListsTheTypes()
        {
            _component.Types = _catalog;
            var field = RoadDrawingOverlay.CreatePanel(() => _component).Q<PopupField<string>>();

            Assert.That(field.choices, Is.EqualTo(StandardRoadTypes.All.Select(type => type.Id)));
            Assert.That(field.formatListItemCallback("city-two-lane"), Is.EqualTo("街の2車線"));
            Assert.That(field.value, Is.EqualTo("city-two-lane"));
        }

        [Test]
        public void MissingType_FallsBackToTheFirst()
        {
            _component.Types = _catalog;
            RoadDrawingSettings.instance.TypeId = "rural-narrow";
            Assert.That(RoadDrawingSettings.instance.TypeFor(_component).Id, Is.EqualTo("rural-narrow"));

            _catalog.Types.RemoveAt(_catalog.Types.Count - 1);
            Assert.That(RoadDrawingSettings.instance.TypeFor(_component).Id, Is.EqualTo("city-avenue"));

            _catalog.Types.Clear();
            Assert.That(RoadDrawingSettings.instance.TypeFor(_component), Is.Null);
            Assert.That(() => RoadDrawingOverlay.CreatePanel(() => _component), Throws.Nothing);
        }

        [Test]
        public void Gap_FollowsTheTypeUntilItIsSet()
        {
            RoadDrawingSettings settings = RoadDrawingSettings.instance;
            RoadType city = StandardRoadTypes.All.Single(type => type.Id == "city-two-lane");
            RoadType narrow = StandardRoadTypes.All.Single(type => type.Id == "rural-narrow");
            Assert.That(settings.GapFor(city), Is.EqualTo(13).Within(1e-9));
            Assert.That(settings.GapFor(narrow), Is.EqualTo(5).Within(1e-9));

            settings.Gap = 30;
            Assert.That(settings.GapFor(narrow), Is.EqualTo(30));
        }

        [Test]
        public void ClosedNetwork_DoesNotBreakThePanel() =>
            Assert.That(() => RoadDrawingOverlay.CreatePanel(() => null), Throws.Nothing);
    }
}
