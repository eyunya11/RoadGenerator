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

        /// <summary>坂の整え方。</summary>
        public SlopePlan Slope = NewSlope();

        /// <summary>平行なコピーの作り方。間隔は、0なら道路の幅から決め、負にはしない。</summary>
        public CopyPlan Copy = new CopyPlan();

        /// <summary>コピーを、進む向きの左に作るか。</summary>
        public bool IsCopyOnLeft;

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
            Slope = NewSlope();
            Copy = new CopyPlan();
            IsCopyOnLeft = false;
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

            return WidthOf(type, true) + WidthOf(type, false) + SpaceBetween;
        }

        /// <summary>コピーで実際に使う間隔。自動なら、向かい合う側の幅から決める。いつも正の数。</summary>
        /// <param name="copy">コピーの種類。元と同じなら null。</param>
        /// <param name="isSourceReversed">元の道路の向きが、区間の進む向きと逆か。</param>
        public double CopyGapFor(RoadType source, RoadType copy, bool isSourceReversed = false)
        {
            if (Copy.Gap > 0 || source == null)
            {
                return Math.Max(0, Copy.Gap);
            }

            bool isCopyReversed = isSourceReversed != Copy.IsReversed;
            return WidthOf(source, IsCopyOnLeft != isSourceReversed)
                + WidthOf(copy ?? source, IsCopyOnLeft == isCopyReversed) + SpaceBetween;
        }

        // 高さが0のままだと、「山なり・くぼみ」を選んでも何も変わらず、使い方が伝わらない。
        private static SlopePlan NewSlope() => new SlopePlan { Rise = 2 };

        /// <summary>中心線から、片側の端までの幅。形を作れない種類なら0。</summary>
        private static double WidthOf(RoadType type, bool isLeft)
        {
            if (!type.IsValid)
            {
                return 0;
            }

            SectionLayout layout = SectionLayout.Build(type.SectionFor(RoadForm.Auto), false);
            return isLeft ? layout.LeftWidth : layout.RightWidth;
        }
    }
}
