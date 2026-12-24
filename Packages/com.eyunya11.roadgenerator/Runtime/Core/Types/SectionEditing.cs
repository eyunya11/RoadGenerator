using System;
using System.Collections.Generic;
using System.Linq;

namespace RoadGenerator.Core
{
    /// <summary>道路の断面を直す操作。渡した断面を直接直す。直せないときは何も変えず、false を返す。</summary>
    public static class SectionEditing
    {
        /// <summary>同じ帯を隣に足す。線は、元の帯の右側にあったものを、足した2つの右側に残す。</summary>
        public static bool Insert(RoadSection section, int index)
        {
            SectionBand band = section.Bands[index];
            section.Bands.Insert(index + 1, band.Clone());
            band.RightLine = LineStyle.Auto;
            band.RightLineColor = LineColor.White;
            return true;
        }

        /// <summary>帯を消す。左隣が同じ種類なら、消した帯の右側の線を引き継ぐ。足した帯を消すと、元に戻る。</summary>
        public static bool Remove(RoadSection section, int index)
        {
            if (IsLastLane(section, index))
            {
                return false;
            }

            SectionBand removed = section.Bands[index];
            if (index > 0 && section.Bands[index - 1].Kind == removed.Kind)
            {
                section.Bands[index - 1].RightLine = removed.RightLine;
                section.Bands[index - 1].RightLineColor = removed.RightLineColor;
            }

            section.Bands.RemoveAt(index);
            return true;
        }

        /// <param name="to">動かしたあとの、帯の並びでの番号。</param>
        public static bool Move(RoadSection section, int index, int to)
        {
            if (to < 0 || to >= section.Bands.Count)
            {
                return false;
            }

            SectionBand band = section.Bands[index];
            section.Bands.RemoveAt(index);
            section.Bands.Insert(to, band);
            return true;
        }

        /// <summary>
        /// 帯の種類を変える。幅は、その種類でよくある値にする。車線にするときの向きは、いちばん近い車線と同じ。
        /// ほかに車線がなければ、両方向にする。
        /// </summary>
        public static bool SetKind(RoadSection section, int index, BandKind kind)
        {
            SectionBand band = section.Bands[index];
            if (band.Kind == kind)
            {
                return true;
            }

            if (IsLastLane(section, index))
            {
                return false;
            }

            if (kind == BandKind.Lane)
            {
                band.Direction = section.Bands
                    .Select((other, i) => (Band: other, Distance: Math.Abs(i - index)))
                    .Where(other => other.Band.Kind == BandKind.Lane)
                    .OrderBy(other => other.Distance).FirstOrDefault().Band?.Direction ?? LaneDirection.Both;
            }

            band.Kind = kind;
            band.Width = UsualWidth(kind);
            return true;
        }

        /// <summary>
        /// 中央から片側の並びを、もう片側へ鏡のように写す。中央は、中央分離帯か、向きが分かれる境目。
        /// どちらもなければ、車線の並び全体を中央とみなし、その外側だけを写す。
        /// </summary>
        public static void Mirror(RoadSection section, bool isLeftToRight)
        {
            RoadSection source = isLeftToRight ? section : section.Reversed();
            (int from, int to) = FindMiddle(source.Bands);

            // 境目の線は左の帯が持つので、逆の並びも、線がそろった Reversed から取る。
            RoadSection reversed = source.Reversed();
            List<SectionBand> bands = source.Bands.Take(to).Concat(reversed.Bands.Skip(source.Bands.Count - from))
                .Select(band => band.Clone()).ToList();
            if (from > 0 && to > from)
            {
                bands[to - 1].RightLine = bands[from - 1].RightLine;
                bands[to - 1].RightLineColor = bands[from - 1].RightLineColor;
            }

            var mirrored = new RoadSection { Bands = bands };
            section.Bands = isLeftToRight ? mirrored.Bands : mirrored.Reversed().Bands;
        }

        /// <summary>残り1本の車線か。車線がないと形を作れないので、消したり、ほかの種類に変えたりはできない。</summary>
        public static bool IsLastLane(RoadSection section, int index) =>
            section.Bands[index].Kind == BandKind.Lane && section.Bands.Count(IsLane) == 1;

        private static bool IsLane(SectionBand band) => band.Kind == BandKind.Lane;

        private static double UsualWidth(BandKind kind) => kind switch
        {
            BandKind.Lane => 3,
            BandKind.Shoulder => 0.5,
            BandKind.Median => 1.5,
            BandKind.Sidewalk => 2,
            BandKind.Gutter => 0.5,
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null),
        };

        /// <summary>中央とみなす帯の範囲。<c>To</c> は含まない。境目だけのときは、2つが等しい。</summary>
        private static (int From, int To) FindMiddle(List<SectionBand> bands)
        {
            int firstLane = bands.FindIndex(IsLane);
            int lastLane = bands.FindLastIndex(IsLane);

            // 端にある分離帯を中央にすると、車線がなくなってしまう。
            int[] medians = Enumerable.Range(firstLane, lastLane - firstLane)
                .Where(i => bands[i].Kind == BandKind.Median).ToArray();
            if (medians.Length == 1)
            {
                return (medians[0], medians[0] + 1);
            }

            int[] lanes = Enumerable.Range(0, bands.Count)
                .Where(i => IsLane(bands[i]) && bands[i].Direction != LaneDirection.Both).ToArray();
            (int From, int To)[] turns = lanes.Zip(lanes.Skip(1), (left, right) => (From: left, To: right))
                .Where(pair => bands[pair.From].Direction != bands[pair.To].Direction)
                .Select(pair => (pair.From + 1, pair.To)).ToArray();
            return turns.Length > 0
                ? turns.OrderBy(turn => Math.Abs(turn.From + turn.To - bands.Count)).First()
                : (firstLane, lastLane + 1);
        }
    }
}
