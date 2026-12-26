using System.Collections.Generic;
using System.Linq;
using RoadGenerator.UnityRuntime;
using UnityEditor;
using UnityEngine;

namespace RoadGenerator.UnityEditorTools.Tests
{
    /// <summary>
    /// 信号のテストで使う、仮のモデルの組。再生を始めても残るように、アセットとして保存する。
    /// 灯器は1つの箱で、材質は、青、青（人の形）、黄、赤、箱の順。
    /// </summary>
    internal static class SignalTestModels
    {
        private const string Folder = "Assets/SignalTestModels";

        private static readonly string[] Heads =
        {
            "_carSignal", "_carSignalVertical", "_walkSignal", "_oldCarSignal", "_oldCarSignalVertical", "_oldWalkSignal",
        };

        private static readonly string[] Lights = { "_green", "_yellow", "_red" };

        /// <param name="heads">入れる灯器の欄。省くと、すべて。</param>
        public static RoadObjectSet Create(params string[] heads)
        {
            Delete();
            AssetDatabase.CreateFolder("Assets", "SignalTestModels");
            GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            GameObject plain = PrefabUtility.SaveAsPrefabAsset(box, $"{Folder}/Plain.prefab");
            Object.DestroyImmediate(box);

            var set = ScriptableObject.CreateInstance<RoadObjectSet>();
            var fields = new SerializedObject(set);
            foreach (string field in new[] { "_tallPost", "_shortPost", "_pushButton" })
            {
                fields.FindProperty(field).objectReferenceValue = plain;
            }

            foreach (string field in heads.Length > 0 ? heads : Heads)
            {
                fields.FindProperty(field).objectReferenceValue = CreateHead(field);
            }

            fields.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.CreateAsset(set, $"{Folder}/Set.asset");
            return set;
        }

        public static void Delete() => AssetDatabase.DeleteAsset(Folder);

        /// <summary>灯器。モデルの組から置いた順。</summary>
        public static SignalHead[] HeadsOf(Component parent, bool isWalk) => parent
            .GetComponentsInChildren<SignalHead>(true).Where(head => head.name.EndsWith("WalkSignal") == isWalk).ToArray();

        /// <summary>つけた材質になっている灯り。0が青、1が黄、2が赤。消えていれば-1。</summary>
        public static int LitOf(SignalHead head)
        {
            Material[] materials = head.GetComponent<Renderer>().sharedMaterials;
            bool[] lit = materials.Select(material => material.name.EndsWith("Lit")).ToArray();
            if (lit[0] != lit[1] || lit[4] || lit.Skip(1).Count(isLit => isLit) > 1)
            {
                return -2;
            }

            int index = System.Array.LastIndexOf(lit, true);
            return index < 0 ? -1 : index - 1;
        }

        private static GameObject CreateHead(string name)
        {
            GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            var renderer = box.GetComponent<MeshRenderer>();
            var unlit = new List<Material>();
            for (int i = 0; i < 5; i++)
            {
                unlit.Add(CreateMaterial($"{name}{i}"));
            }

            renderer.sharedMaterials = unlit.ToArray();
            var fields = new SerializedObject(box.AddComponent<SignalHead>());
            for (int light = 0; light < Lights.Length; light++)
            {
                SerializedProperty lamps = fields.FindProperty(Lights[light]);
                lamps.arraySize = light == 0 ? 2 : 1;
                for (int i = 0; i < lamps.arraySize; i++)
                {
                    int index = light == 0 ? i : light + 1;
                    SerializedProperty lamp = lamps.GetArrayElementAtIndex(i);
                    lamp.FindPropertyRelative("Renderer").objectReferenceValue = renderer;
                    lamp.FindPropertyRelative("Index").intValue = index;
                    lamp.FindPropertyRelative("Lit").objectReferenceValue = CreateMaterial($"{name}{index}Lit");
                    lamp.FindPropertyRelative("Unlit").objectReferenceValue = unlit[index];
                }
            }

            fields.ApplyModifiedPropertiesWithoutUndo();
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(box, $"{Folder}/{name}.prefab");
            Object.DestroyImmediate(box);
            return prefab;
        }

        private static Material CreateMaterial(string name)
        {
            var material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(material, $"{Folder}/{name}.mat");
            return material;
        }
    }
}
