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
        private const double Tolerance = 1e-9;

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
