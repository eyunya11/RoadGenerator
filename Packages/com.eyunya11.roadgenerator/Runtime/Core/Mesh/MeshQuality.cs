using System;

namespace RoadGenerator.Core
{
    /// <summary>道路の見た目の細かさ。</summary>
    [Serializable]
    public class MeshQuality
    {
        /// <summary>カーブを直線に分けるときの、元の形との離れの上限（m）。</summary>
        public double CurveError = 0.02;

        /// <summary>車道の中央を高くして、水を外へ流す形にするか。</summary>
        public bool Crown = true;

        /// <summary>縁石の段差を作るか。切ると、歩道と同じ高さの面になる。</summary>
        public bool KerbShape = true;

        public bool Lines = true;

        /// <summary>破線を引くか。<see cref="Lines"/> を切ると、これも引かない。</summary>
        public bool DashedLines = true;

        /// <summary>「止まれ」の文字を書くか。<see cref="Lines"/> を切ると、これも書かない。</summary>
        public bool RoadText = true;

        /// <summary>街路樹や街灯を置くか。</summary>
        public bool Objects = true;

        /// <summary>メッシュを区切る長さ（m）。</summary>
        public double ChunkLength = 100;

        /// <summary>リアル寄り。</summary>
        public static MeshQuality Realistic => new MeshQuality();

        /// <summary>低品質寄り。</summary>
        public static MeshQuality Simple => new MeshQuality { CurveError = 0.05, Crown = false };

        /// <summary>当たり判定用。</summary>
        public static MeshQuality Collision =>
            new MeshQuality { CurveError = 0.05, Crown = false, Lines = false, DashedLines = false, RoadText = false };

        /// <summary>遠くから見るための粗さにする。</summary>
        /// <param name="level">0は元のまま。1、2の順に粗くなる。</param>
        public MeshQuality AtLevel(int level)
        {
            var quality = (MeshQuality)MemberwiseClone();
            if (level >= 1)
            {
                quality.CurveError *= level == 1 ? 5 : 25;
                quality.RoadText = false;
            }

            if (level >= 2)
            {
                quality.KerbShape = false;
                quality.DashedLines = false;
            }

            return quality;
        }
    }
}
