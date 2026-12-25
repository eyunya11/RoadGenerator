using System;
using System.IO;
using System.Linq;
using RoadGenerator.Core;
using RoadGenerator.UnityRuntime;
using UnityEditor;
using UnityEngine;

namespace RoadGenerator.DevTools
{
    /// <summary>
    /// パッケージに付ける種類、材質、置く物のモデルを作る。Coreの標準の種類を変えたら、もう一度実行する。
    /// すでにあるファイルは中身だけを直すので、シーンからの参照は切れない。
    /// </summary>
    public static class StandardAssetBuilder
    {
        internal const string Root = "Packages/com.eyunya11.roadgenerator/Runtime/Unity/Standard";

        public static void Build()
        {
            var catalog = Load(Root + "/RoadTypeCatalog.asset", ScriptableObject.CreateInstance<RoadTypeCatalog>);
            catalog.Types.Clear();
            foreach (RoadType type in StandardRoadTypes.All)
            {
                var asset = Load($"{Root}/Types/{type.Id}.asset", ScriptableObject.CreateInstance<RoadTypeAsset>);
                asset.Type = type;
                EditorUtility.SetDirty(asset);
                catalog.Types.Add(asset);
            }

            EditorUtility.SetDirty(catalog);

            var materials = Load(Root + "/RoadMaterialSet.asset", ScriptableObject.CreateInstance<RoadMaterialSet>);
            var fields = new SerializedObject(materials);
            foreach (string name in Enum.GetNames(typeof(SurfaceKind)).Append("Missing"))
            {
                fields.FindProperty("_" + char.ToLowerInvariant(name[0]) + name.Substring(1)).objectReferenceValue =
                    LoadMaterial($"{Root}/Materials/{name}.mat", ColorOf(name));
            }

            fields.ApplyModifiedPropertiesWithoutUndo();
            StandardObjectBuilder.Build();
            AssetDatabase.SaveAssets();
        }

        private static string ColorOf(string name) => name switch
        {
            "Asphalt" => "#4A4A4D",
            "WhiteLine" => "#E8E8E3",
            "OrangeLine" => "#E08A1F",
            "Kerb" => "#B5B3AD",
            "Sidewalk" => "#A39E94",
            "Median" => "#708054",
            "Gutter" => "#8F8F8A",
            "Side" => "#7A7369",
            "Missing" => "#9E9E9E",
            _ => throw new ArgumentOutOfRangeException(nameof(name), name, null),
        };

        internal static Material LoadMaterial(string path, string htmlColor)
        {
            Material material = Load(path, () => new Material(Shader.Find("Universal Render Pipeline/Lit")));
            ColorUtility.TryParseHtmlString(htmlColor, out Color color);
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Smoothness", 0.1f);
            EditorUtility.SetDirty(material);
            return material;
        }

        internal static T Load<T>(string path, Func<T> create)
            where T : UnityEngine.Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset != null)
            {
                return asset;
            }

            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)));
            AssetDatabase.Refresh();
            asset = create();
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }
    }
}
