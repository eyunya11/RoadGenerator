using System;
using System.Collections.Generic;

namespace RoadGenerator.Core
{
    /// <summary>同じ場所にある頂点に、同じ番号を付ける。</summary>
    internal sealed class PointWelder
    {
        private const double SamePlace = 1e-4;
        private const double CellSize = 1e-2;

        private readonly List<Vec3> _points = new List<Vec3>();
        private readonly Dictionary<long, List<int>> _cells = new Dictionary<long, List<int>>();

        public int Count => _points.Count;

        public Vec3 PointAt(int index) => _points[index];

        /// <summary>その場所の番号。なければ足す。</summary>
        public int Add(Vec3 point)
        {
            int known = Find(point, _points.Count);
            if (known >= 0)
            {
                return known;
            }

            long cell = KeyOf(CellOf(point.X), CellOf(point.Y), CellOf(point.Z));
            if (!_cells.TryGetValue(cell, out List<int> members))
            {
                _cells[cell] = members = new List<int>(1);
            }

            members.Add(_points.Count);
            return AddNew(point);
        }

        /// <summary>ほかの頂点とまとめない点を足す。</summary>
        public int AddNew(Vec3 point)
        {
            _points.Add(point);
            return _points.Count - 1;
        }

        /// <param name="limit">これより小さい番号だけを探す。</param>
        /// <returns>なければ -1。</returns>
        public int Find(Vec3 point, int limit)
        {
            for (long x = CellOf(point.X - SamePlace); x <= CellOf(point.X + SamePlace); x++)
            {
                for (long y = CellOf(point.Y - SamePlace); y <= CellOf(point.Y + SamePlace); y++)
                {
                    for (long z = CellOf(point.Z - SamePlace); z <= CellOf(point.Z + SamePlace); z++)
                    {
                        if (_cells.TryGetValue(KeyOf(x, y, z), out List<int> members))
                        {
                            foreach (int index in members)
                            {
                                if (index < limit && (_points[index] - point).Length < SamePlace)
                                {
                                    return index;
                                }
                            }
                        }
                    }
                }
            }

            return -1;
        }

        /// <summary>升目の番号を1つにまとめる。離れた升目と同じになっても、点の離れを調べるので、間違えない。</summary>
        private static long KeyOf(long x, long y, long z) => unchecked((x * 73856093) ^ (y * 19349663) ^ (z * 83492791));

        private static long CellOf(double value) => (long)Math.Floor(value / CellSize);
    }
}
