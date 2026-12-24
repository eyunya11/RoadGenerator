using System;

namespace RoadGenerator.Core
{
    /// <summary>道路の種類。</summary>
    [Serializable]
    public class RoadType
    {
        /// <summary>道路から種類を探すための名前。変えると、引いてある道路から見つからなくなる。</summary>
        public string Id = "";

        public string Name = "";

        /// <summary>設計速度（km/h）。カーブと坂の目安に使う。</summary>
        public int DesignSpeed = 40;

        public RoadSection Ground = new RoadSection();

        /// <summary>高架に専用の断面を使うか。使わなければ、地面と同じにする。</summary>
        public bool HasBridge;

        public RoadSection Bridge = new RoadSection();

        /// <summary>トンネルに専用の断面を使うか。使わなければ、地面と同じにする。</summary>
        public bool HasTunnel;

        public RoadSection Tunnel = new RoadSection();

        public RoadObjectRow StreetTree = new RoadObjectRow { EdgeDistance = 0.75, Spacing = 20 };

        public RoadObjectRow StreetLight = new RoadObjectRow { EdgeDistance = 0.5, Spacing = 40 };

        /// <summary>形を作れる設定になっているか。</summary>
        public bool IsValid =>
            DesignStandard.IsSupported(DesignSpeed)
            && Ground.IsValid
            && (!HasBridge || Bridge.IsValid)
            && (!HasTunnel || Tunnel.IsValid);

        /// <summary>使う断面と置く物がすべて、左右同じか。違えば、道路の向きを逆にすると見た目が変わる。</summary>
        public bool IsSymmetric =>
            Ground.IsSymmetric && (!HasBridge || Bridge.IsSymmetric) && (!HasTunnel || Tunnel.IsSymmetric)
            && (!StreetTree.IsOn || StreetTree.Side == RoadSide.Both)
            && (!StreetLight.IsOn || StreetLight.Side == RoadSide.Both);

        public RoadObjectRow RowFor(RoadObjectKind kind) =>
            kind == RoadObjectKind.StreetTree ? StreetTree : StreetLight;

        public RoadType Clone()
        {
            var copy = (RoadType)MemberwiseClone();
            copy.Ground = Ground.Clone();
            copy.Bridge = Bridge.Clone();
            copy.Tunnel = Tunnel.Clone();
            copy.StreetTree = StreetTree.Clone();
            copy.StreetLight = StreetLight.Clone();
            return copy;
        }

        /// <summary>使う断面。自動のときは、地形に合わせる機能ができるまで地面とする。</summary>
        public RoadSection SectionFor(RoadForm form)
        {
            if (form == RoadForm.Bridge && HasBridge)
            {
                return Bridge;
            }

            return form == RoadForm.Tunnel && HasTunnel ? Tunnel : Ground;
        }
    }
}
