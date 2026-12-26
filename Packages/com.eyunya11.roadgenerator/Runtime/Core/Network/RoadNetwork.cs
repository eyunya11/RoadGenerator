using System;
using System.Collections.Generic;
using System.Linq;

namespace RoadGenerator.Core
{
    /// <summary>道路と、そのつながり。保存するデータ。書き換えるときは <see cref="RoadNetworkEditor"/> を使う。</summary>
    [Serializable]
    public class RoadNetwork
    {
        /// <summary>いまのデータの版。これより新しいデータは読み込まない。</summary>
        public const int CurrentVersion = 6;

        /// <summary>高さの点（<see cref="Road.Heights"/>）を使い始めた版。</summary>
        internal const int HeightsVersion = 2;

        /// <summary>置く物の範囲（<see cref="RangeKind.Objects"/>）を使い始めた版。</summary>
        internal const int ObjectsVersion = 3;

        /// <summary>道路の交わり（<see cref="Crossings"/>）を使い始めた版。</summary>
        internal const int CrossingsVersion = 4;

        /// <summary>手で変えた設備（<see cref="JunctionEdits"/>）と、途中の横断歩道を使い始めた版。</summary>
        internal const int EquipmentVersion = 5;

        /// <summary>信号の形と秒数（<see cref="JunctionEdit.Signal"/>）と、押しボタンを使い始めた版。</summary>
        internal const int SignalsVersion = 6;

        /// <summary>使っている機能に要る、いちばん古い版。古い道具で開いても、中身を黙って捨てないようにするため。</summary>
        public int Version = 1;

        /// <summary>次に作る点、道路、交わり、横断歩道の番号。</summary>
        public int NextId = 1;

        public List<RoadNode> Nodes = new List<RoadNode>();
        public List<Road> Roads = new List<Road>();
        public List<RoadCrossing> Crossings = new List<RoadCrossing>();
        public List<JunctionEdit> JunctionEdits = new List<JunctionEdit>();
        public List<RoadCrosswalk> Crosswalks = new List<RoadCrosswalk>();

        /// <returns>なければ null。</returns>
        public RoadNode FindNode(int id) => Nodes.Find(node => node.Id == id);

        /// <returns>なければ null。</returns>
        public Road FindRoad(int id) => Roads.Find(road => road.Id == id);

        /// <returns>なければ null。</returns>
        public RoadCrossing FindCrossing(int id) => Crossings.Find(crossing => crossing.Id == id);

        /// <returns>なければ null。</returns>
        public RoadCrosswalk FindCrosswalk(int id) => Crosswalks.Find(crosswalk => crosswalk.Id == id);

        public RoadNetwork Clone()
        {
            var copy = (RoadNetwork)MemberwiseClone();
            copy.Nodes = Nodes.Select(node => node.Clone()).ToList();
            copy.Roads = Roads.Select(road => road.Clone()).ToList();
            copy.Crossings = Crossings.Select(crossing => crossing.Clone()).ToList();
            copy.JunctionEdits = JunctionEdits.Select(edit => edit.Clone()).ToList();
            copy.Crosswalks = Crosswalks.Select(crosswalk => crosswalk.Clone()).ToList();
            return copy;
        }

        /// <returns>なければ null。</returns>
        internal JunctionEdit FindJunctionEdit(int placeId) =>
            JunctionEdits.Find(edit => edit.PlaceIds.Contains(placeId));

        internal bool HasPlace(int id) => FindNode(id) != null || FindCrossing(id) != null;

        /// <summary>点か交わりを通る道路と、そこで終わる道路。</summary>
        internal IEnumerable<int> RoadsAt(int placeId)
        {
            RoadCrossing crossing = FindCrossing(placeId);
            if (crossing != null)
            {
                return new[] { crossing.FirstRoadId, crossing.SecondRoadId };
            }

            int host = FindNode(placeId)?.OnRoadId ?? 0;
            return Roads.Where(road => road.Uses(placeId) || road.Id == host).Select(road => road.Id);
        }
    }
}
