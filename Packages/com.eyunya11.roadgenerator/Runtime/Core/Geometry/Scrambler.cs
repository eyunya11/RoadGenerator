namespace RoadGenerator.Core
{
    /// <summary>番号から、いつも同じになる、ばらばらの値を決める。作り直しても、ほかの所を直しても変わらない。</summary>
    internal static class Scrambler
    {
        /// <summary>近い番号どうしでも、決まった並びにならない数にする（MurmurHash3の仕上げの計算）。</summary>
        public static uint Scramble(uint value)
        {
            unchecked
            {
                value = (value ^ (value >> 16)) * 0x85ebca6b;
                value = (value ^ (value >> 13)) * 0xc2b2ae35;
                return value ^ (value >> 16);
            }
        }

        /// <summary>0以上、<paramref name="count"/> 未満の整数を選ぶ。</summary>
        /// <param name="purpose">使い道ごとに変える数。同じ番号から選ぶほかの値と、そろわないようにする。</param>
        public static int Choose(int id, uint purpose, int count) =>
            (int)(Scramble(unchecked(Scramble((uint)id) + purpose)) % (uint)count);
    }
}
