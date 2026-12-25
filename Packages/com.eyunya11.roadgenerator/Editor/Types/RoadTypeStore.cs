using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using RoadGenerator.Core;
using RoadGenerator.UnityRuntime;
using UnityEditor;
using UnityEngine;

namespace RoadGenerator.UnityEditorTools
{
    /// <summary>道路の種類のアセットを、作る、直す、消す。</summary>
    public static class RoadTypeStore
    {
        private const string Package = "Packages/com.eyunya11.roadgenerator/";
        private const string CopySuffix = " のコピー";

        /// <summary>使う人の種類と一覧を作るフォルダ。</summary>
        public static string Folder { get; set; } = "Assets/RoadGenerator";

        /// <summary>直してよい種類か。付属の種類は、標準の値を保つために直さない。</summary>
        public static bool CanEdit(RoadTypeAsset asset) => IsOwn(asset);

        /// <summary>
        /// 種類をコピーして、道路網の一覧に足す。一覧が付属のものなら、先に使う人の一覧を作って切り替える。
        /// Ctrl+Zでは戻せない。
        /// </summary>
        /// <returns>一覧にない種類なら null。</returns>
        public static RoadTypeAsset Copy(RoadNetworkComponent component, string typeId)
        {
            RoadType source = component.TypeSource.Find(typeId);
            if (source == null)
            {
                return null;
            }

            RoadTypeCatalog catalog = UseOwnCatalog(component);
            var copy = ScriptableObject.CreateInstance<RoadTypeAsset>();
            copy.Type = source.Clone();
            copy.Type.Id = Guid.NewGuid().ToString("N");
            copy.Type.Name = FindName(source.Name, catalog);

            MakeFolder(Folder + "/Types");
            AssetDatabase.CreateAsset(
                copy, AssetDatabase.GenerateUniqueAssetPath($"{Folder}/Types/{FileNameFor(copy.Type.Name)}.asset"));
            catalog.Types.Add(copy);
            Save(catalog);
            return copy;
        }

        /// <summary>
        /// 種類を直し、開いているシーンの道路を合わせる。Ctrl+Zの1回で、種類も道路も戻る。
        /// </summary>
        /// <param name="edit">種類の写しを直す。false を返すと、何も変えない。</param>
        /// <param name="shown">種類を直している画面の、相手の道路網。街路樹などを置くようにしたら、まだ道路がなくても、モデルの組を用意する。</param>
        /// <returns>形を作れない種類になるときと、直してよい種類でないときも false。</returns>
        public static bool Change(
            RoadTypeAsset asset, string undoName, Func<RoadType, bool> edit, RoadNetworkComponent shown = null)
        {
            if (!CanEdit(asset))
            {
                return false;
            }

            RoadType before = asset.Type;
            RoadType after = before.Clone();
            if (!edit(after) || !after.IsValid)
            {
                return false;
            }

            if (JsonUtility.ToJson(after) == JsonUtility.ToJson(before))
            {
                return true;
            }

            RoadNetworkComponent[] networks = IsSameShape(before, after)
                ? Array.Empty<RoadNetworkComponent>()
                : Networks().Where(network =>
                    network.CanEdit && ReferenceEquals(network.TypeSource.Find(before.Id), before)).ToArray();
            RoadNetworkComponent[] placing = !StartsPlacing(before, after)
                ? Array.Empty<RoadNetworkComponent>()
                : networks.Append(shown).Where(network => network != null && network.CanEdit).Distinct().ToArray();
            Undo.IncrementCurrentGroup();
            Undo.RecordObject(asset, undoName);
            Undo.RecordObjects(networks.Union(placing).ToArray(), undoName);
            asset.Type = after;
            EditorUtility.SetDirty(asset);
            foreach (RoadNetworkComponent network in placing)
            {
                RoadNetworkMenu.FillObjects(network);
                PrefabUtility.RecordPrefabInstancePropertyModifications(network);
            }

            Fit(networks, before);
            Undo.FlushUndoRecordObjects();
            Undo.IncrementCurrentGroup();
            return true;
        }

        /// <summary>開いているシーンで、その種類を使っている道路の本数。</summary>
        public static int CountUses(string typeId) =>
            Networks().Sum(network => network.Network.Roads.Count(road => road.TypeId == typeId));

        /// <summary>種類を一覧から外し、アセットをごみ箱へ移す。使っていた道路は、代わりの種類で残る。</summary>
        public static void Delete(RoadNetworkComponent component, RoadTypeAsset asset)
        {
            if (!CanEdit(asset))
            {
                return;
            }

            RoadType before = asset.Type;
            RoadNetworkComponent[] networks = Networks().Where(network =>
                network.CanEdit && ReferenceEquals(network.TypeSource.Find(before.Id), before)).ToArray();
            if (IsOwn(component.Types))
            {
                component.Types.Types.Remove(asset);
                Save(component.Types);
            }

            AssetDatabase.MoveAssetToTrash(AssetDatabase.GetAssetPath(asset));
            Undo.IncrementCurrentGroup();
            Undo.RecordObjects(networks, "種類を消す");
            Fit(networks, before);
            Undo.FlushUndoRecordObjects();
            Undo.IncrementCurrentGroup();
        }

        /// <summary>種類の中身が変わったあとに、その種類の道路を合わせて作り直す。</summary>
        private static void Fit(IEnumerable<RoadNetworkComponent> networks, RoadType before)
        {
            foreach (RoadNetworkComponent network in networks)
            {
                network.Edit(editor => editor.TypeChanged(before));
                PrefabUtility.RecordPrefabInstancePropertyModifications(network);
            }
        }

        /// <summary>街路樹か街灯が、オフからオンに変わったか。</summary>
        private static bool StartsPlacing(RoadType before, RoadType after) =>
            ((RoadObjectKind[])Enum.GetValues(typeof(RoadObjectKind)))
                .Any(kind => after.RowFor(kind).IsOn && !before.RowFor(kind).IsOn);

        private static bool IsSameShape(RoadType a, RoadType b)
        {
            RoadType renamed = a.Clone();
            renamed.Name = b.Name;
            return JsonUtility.ToJson(renamed) == JsonUtility.ToJson(b);
        }

        private static bool IsOwn(ScriptableObject asset) =>
            asset != null && !AssetDatabase.GetAssetPath(asset).StartsWith(Package) && AssetDatabase.IsOpenForEdit(asset);

        // 使っていないシーンの部品や、プレハブを開いている画面の部品も見つける。
        private static IEnumerable<RoadNetworkComponent> Networks() =>
            Resources.FindObjectsOfTypeAll<RoadNetworkComponent>()
                .Where(network => !EditorUtility.IsPersistent(network) && network.gameObject.scene.IsValid());

        private static RoadTypeCatalog UseOwnCatalog(RoadNetworkComponent component)
        {
            if (IsOwn(component.Types))
            {
                return component.Types;
            }

            RoadTypeCatalog old = component.Types != null
                ? component.Types
                : AssetDatabase.LoadAssetAtPath<RoadTypeCatalog>(RoadNetworkMenu.Standard + "RoadTypeCatalog.asset");
            string path = Folder + "/RoadTypeCatalog.asset";
            var catalog = AssetDatabase.LoadAssetAtPath<RoadTypeCatalog>(path);
            if (catalog == null)
            {
                MakeFolder(Folder);
                catalog = ScriptableObject.CreateInstance<RoadTypeCatalog>();
                AssetDatabase.CreateAsset(catalog, path);
            }

            // 保存する前にほかのアセットを作ると、Unityがファイルから読み直し、足した種類が消える。
            catalog.Types.AddRange(
                old.Types.Where(asset => asset != null && catalog.Find(asset.Type.Id) == null).ToArray());
            Save(catalog);
            component.Types = catalog;
            EditorUtility.SetDirty(component);
            PrefabUtility.RecordPrefabInstancePropertyModifications(component);
            return catalog;
        }

        private static string FindName(string source, RoadTypeCatalog catalog)
        {
            string first = Regex.Replace(source, CopySuffix + @"( \d+)?$", "") + CopySuffix;
            var used = new HashSet<string>(catalog.Types.Where(asset => asset != null).Select(asset => asset.Type.Name));
            return Enumerable.Range(1, used.Count + 1)
                .Select(number => number == 1 ? first : $"{first} {number}").First(name => !used.Contains(name));
        }

        private static string FileNameFor(string name) =>
            string.Concat(name.Select(letter => Path.GetInvalidFileNameChars().Contains(letter) ? '_' : letter));

        private static void MakeFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path))
            {
                return;
            }

            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            MakeFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        private static void Save(RoadTypeCatalog catalog)
        {
            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssetIfDirty(catalog);
        }
    }
}
