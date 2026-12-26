using System;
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
        public void EverySnap_CanBeSwitched()
        {
            RoadDrawingSettings settings = RoadDrawingSettings.instance;
            Assert.That(OnSnaps(), Has.Length.EqualTo(10));

            // どの種類にも、対応する切り替えがある。
            var kinds = ((SnapKind[])Enum.GetValues(typeof(SnapKind))).Where(kind => kind != SnapKind.None);
            foreach (SnapKind kind in kinds)
            {
                settings.SetSnaps(new[] { kind }, false);
                Assert.That(OnSnaps(), Has.Length.EqualTo(9), $"{kind}");
                settings.SetSnaps(new[] { kind }, true);
            }

            settings.SetSnaps(kinds.ToArray(), false);
            settings.SetSnaps(kinds.ToArray(), false);
            Assert.That(OnSnaps(), Is.Empty);
            Assert.That(settings.SnapsOff, Is.Unique);

            settings.SetSnaps(new[] { SnapKind.Parallel, SnapKind.ParallelSquare }, true);
            Assert.That(OnSnaps(), Is.EqualTo(new[] { "近くの道路と平行・直角" }));
        }

        [Test]
        public void ClosedNetwork_DoesNotBreakThePanel() =>
            Assert.That(() => RoadDrawingOverlay.CreatePanel(() => null), Throws.Nothing);

        /// <summary>焦点をSceneへ返す欄だと、押しても文字を打てない。</summary>
        [Test]
        public void EveryTextInput_KeepsTheKeys()
        {
            VisualElement panel = new RoadDrawingOverlay().CreatePanelContent();
            VisualElement[] inputs = panel.Query<TextField>().ToList().Cast<VisualElement>()
                .Concat(panel.Query<DoubleField>().ToList()).ToArray();
            Assert.That(inputs.OfType<TextField>(), Is.Not.Empty);
            Assert.That(inputs.OfType<DoubleField>(), Is.Not.Empty);
            Assert.That(inputs.Where(input => !RoadDrawingOverlay.TakesText(input)).Select(input => input.name), Is.Empty);
            Assert.That(RoadDrawingOverlay.TakesText(panel.Q<Button>()), Is.False);
        }

        /// <summary>欄でオンになっている吸い付き。</summary>
        private string[] OnSnaps() => RoadDrawingOverlay.CreatePanel(() => _component).Q<Foldout>().contentContainer
            .Query<Toggle>().ToList().Where(toggle => toggle.value).Select(toggle => toggle.label).ToArray();
    }
}
