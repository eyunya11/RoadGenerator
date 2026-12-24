using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using RoadGenerator.Core;
using RoadGenerator.UnityRuntime;
using UnityEditor;
using UnityEngine;

namespace RoadGenerator.UnityEditorTools.Tests
{
    public class RoadAssetTests
    {
        private const string Standard = "Packages/com.eyunya11.roadgenerator/Runtime/Unity/Standard/";
        private const string TemporaryPath = "Assets/RoadAssetTests.asset";

        [TearDown]
        public void TearDown() => AssetDatabase.DeleteAsset(TemporaryPath);

        [Test]
        public void StandardCatalog_MatchesTheStandardTypes()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<RoadTypeCatalog>(Standard + "RoadTypeCatalog.asset");

            Assert.That(
                catalog.Types.Select(asset => JsonUtility.ToJson(asset.Type)),
                Is.EqualTo(StandardRoadTypes.All.Select(type => JsonUtility.ToJson(type))));
        }

        [Test]
        public void StandardMaterials_CoverEverySurface()
        {
            var materials = AssetDatabase.LoadAssetAtPath<RoadMaterialSet>(Standard + "RoadMaterialSet.asset");
            var all = new List<Material> { materials.Missing };
            all.AddRange(Enum.GetValues(typeof(SurfaceKind)).Cast<SurfaceKind>().Select(materials.For));

            Assert.That(all, Has.All.Not.Null);
            Assert.That(all, Is.Unique);
        }

        [Test]
        public void Find_SkipsEmptySlots_AndPrefersTheFirst()
        {
            RoadTypeAsset first = Create("a", "先");
            RoadTypeAsset second = Create("a", "後");
            var catalog = ScriptableObject.CreateInstance<RoadTypeCatalog>();
            catalog.Types.AddRange(new[] { null, first, second });

            Assert.That(catalog.Find("a").Name, Is.EqualTo("先"));
            Assert.That(catalog.Find("b"), Is.Null);
        }

        [Test]
        public void SavedType_KeepsItsNumbers()
        {
            RoadType type = StandardRoadTypes.All[0];
            type.Ground.Bands[0].Width = 3.1;
            type.Ground.KerbHeight = 1.0 / 3;
            string expected = JsonUtility.ToJson(type);
            RoadTypeAsset asset = Create("", "");
            asset.Type = type;
            AssetDatabase.CreateAsset(asset, TemporaryPath);
            AssetDatabase.SaveAssets();
            Resources.UnloadAsset(asset);
            AssetDatabase.ImportAsset(TemporaryPath, ImportAssetOptions.ForceUpdate);
            RoadType loaded = AssetDatabase.LoadAssetAtPath<RoadTypeAsset>(TemporaryPath).Type;

            Assert.That(JsonUtility.ToJson(loaded), Is.EqualTo(expected));
            Assert.That(loaded.Ground.KerbHeight, Is.EqualTo(1.0 / 3));
        }

        private static RoadTypeAsset Create(string id, string name)
        {
            var asset = ScriptableObject.CreateInstance<RoadTypeAsset>();
            asset.Type = new RoadType { Id = id, Name = name };
            return asset;
        }
    }
}
