using System;
using System.Collections.Generic;
using System.Linq;

namespace RoadGenerator.Core
{
    /// <summary>断面を、日本の基準と比べる。出典は道路構造令の5条、8条、11条と、円滑化省令の7条。</summary>
    public static class RoadTypeChecker
    {
        private const double LaneWidth = 2.75;
        private const double SharedLaneWidth = 3;
        private const double ShoulderWidth = 0.5;
        private const double SidewalkWidth = 2;
        private const double KerbHeight = 0.15;

        /// <summary>歩道の幅2 mに、並木を置くときに足す1.5 mを加えたもの。</summary>
        private const double SidewalkWidthForTrees = 3.5;

        private const double Tolerance = 1e-9;

        /// <summary>断面と、そこに置く物を調べる。</summary>
        public static IReadOnlyList<RoadTypeNote> Check(RoadType type, RoadForm form)
        {
            RoadSection section = type.SectionFor(form);
            var notes = new List<RoadTypeNote>(Check(section));
            if (type.StreetTree.IsOn && form != RoadForm.Bridge && form != RoadForm.Tunnel)
            {
                int first = section.Bands.FindIndex(SectionLayout.IsCarriageway);
                int last = section.Bands.FindLastIndex(SectionLayout.IsCarriageway);
                AddIfNarrow(RoadSide.Left, section.Bands.FindLastIndex(Math.Max(0, first), IsSidewalk));
                AddIfNarrow(RoadSide.Right, section.Bands.FindIndex(last + 1, IsSidewalk));
            }

            return notes;

            void AddIfNarrow(RoadSide side, int index)
            {
                bool isUsed = type.StreetTree.Side == RoadSide.Both || type.StreetTree.Side == side;
                if (isUsed && index >= 0 && section.Bands[index].Width < SidewalkWidthForTrees - Tolerance)
                {
                    notes.Add(new RoadTypeNote(
                        RoadTypeNoteKind.SidewalkForTrees, index, section.Bands[index].Width, SidewalkWidthForTrees));
                }
            }

            static bool IsSidewalk(SectionBand band) => band.Kind == BandKind.Sidewalk;
        }

        public static IReadOnlyList<RoadTypeNote> Check(RoadSection section)
        {
            var notes = new List<RoadTypeNote>();
            List<SectionBand> bands = section.Bands;
            int firstLane = bands.FindIndex(band => band.Kind == BandKind.Lane);
            int lastLane = bands.FindLastIndex(band => band.Kind == BandKind.Lane);
            for (int i = 0; i < bands.Count; i++)
            {
                switch (bands[i].Kind)
                {
                    case BandKind.Lane:
                        AddIfLess(
                            RoadTypeNoteKind.LaneWidth, i, bands[i].Width,
                            bands[i].Direction == LaneDirection.Both ? SharedLaneWidth : LaneWidth);
                        break;
                    case BandKind.Shoulder:
                        AddIfLess(RoadTypeNoteKind.ShoulderWidth, i, bands[i].Width, ShoulderWidth);
                        break;
                    case BandKind.Sidewalk:
                        AddIfLess(RoadTypeNoteKind.SidewalkWidth, i, bands[i].Width, SidewalkWidth);
                        break;
                }

                bool isOutside = bands[i].Kind == BandKind.Sidewalk || bands[i].Kind == BandKind.Gutter;
                if (isOutside && firstLane < i && i < lastLane)
                {
                    notes.Add(new RoadTypeNote(RoadTypeNoteKind.BetweenLanes, i, 0, 0));
                }
            }

            if (bands.Any(band => band.Kind == BandKind.Sidewalk))
            {
                AddIfLess(RoadTypeNoteKind.KerbHeight, -1, section.KerbHeight, KerbHeight);
            }

            return notes;

            void AddIfLess(RoadTypeNoteKind kind, int index, double actual, double limit)
            {
                if (actual < limit - Tolerance)
                {
                    notes.Add(new RoadTypeNote(kind, index, actual, limit));
                }
            }
        }
    }
}
