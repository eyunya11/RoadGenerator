using System;
using System.Collections.Generic;
using System.Linq;
using RoadGenerator.Core;
using RoadGenerator.UnityRuntime;
using UnityEditor;

namespace RoadGenerator.UnityEditorTools
{
    /// <summary>道路を引く道具の設定。Unityを閉じるまで残る。</summary>
    public sealed class RoadDrawingSettings : ScriptableSingleton<RoadDrawingSettings>
    {
        private const string FirstType = "city-two-lane";

        /// <summary>間隔を決めていないときに、2本の道路の間に空ける幅（m）。</summary>
        private const double SpaceBetween = 2;

        public string TypeId = FirstType;

        /// <summary>地面からの高さ（m）。引き終わっても残し、高架を続けて引けるようにする。</summary>
        public double HeightOffset;

        /// <summary>2本同時に引くか。</summary>
        public bool IsParallel;

        /// <summary>2本目を、進む向きの左に作るか。</summary>
        public bool IsOnLeft;

        /// <summary>2本の中心線の間隔（m）。0なら、道路の幅から決める。</summary>
        public double Gap;

        /// <summary>使わない吸い付き。最初は、どれも使う。</summary>
        public List<SnapKind> SnapsOff = new List<SnapKind>();

        public void SetSnaps(IReadOnlyCollection<SnapKind> kinds, bool isOn)
        {
            SnapsOff.RemoveAll(kinds.Contains);
            if (!isOn)
            {
                SnapsOff.AddRange(kinds);
            }
        }

        public void Reset()
        {
            SnapsOff.Clear();
            TypeId = FirstType;
            HeightOffset = 0;
            IsParallel = false;
            IsOnLeft = false;
            Gap = 0;
        }

        /// <summary>その道路網で選べる種類。</summary>
        public static IReadOnlyList<RoadType> TypesOf(RoadNetworkComponent component) =>
            component.Types == null
                ? StandardRoadTypes.All
                : component.Types.Types.Where(asset => asset != null).Select(asset => asset.Type).ToArray();

        /// <summary>これから引く種類。選んでいた種類が一覧になければ、先頭のもの。</summary>
        /// <returns>一覧が空なら null。</returns>
        public RoadType TypeFor(RoadNetworkComponent component)
        {
            IReadOnlyList<RoadType> types = TypesOf(component);
            return types.FirstOrDefault(type => type.Id == TypeId) ?? types.FirstOrDefault();
        }

        /// <summary>実際に使う間隔。いつも正の数。</summary>
        public double GapFor(RoadType type)
        {
            if (Gap > 0 || type == null)
            {
                return Math.Max(0, Gap);
            }

            SectionLayout layout = SectionLayout.Build(type.SectionFor(RoadForm.Auto), false);
            return layout.LeftWidth + layout.RightWidth + SpaceBetween;
        }
    }
}
