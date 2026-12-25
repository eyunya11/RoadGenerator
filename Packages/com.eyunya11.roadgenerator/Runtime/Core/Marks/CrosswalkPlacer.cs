using System;
using System.Collections.Generic;
using System.Linq;

namespace RoadGenerator.Core
{
    /// <summary>道路の途中の横断歩道を置ける所を調べる。</summary>
    internal sealed class CrosswalkPlacer
    {
        /// <summary>横断歩道の停止線から、道路の端、交差点、ほかの横断歩道まで空ける長さ（m）。</summary>
        private const double FreeLength = 2;

        private const double SearchStep = 0.25;
        private const int Halvings = 20;

        private readonly JunctionRoad _road;
        private readonly double _length;
        private readonly IReadOnlyList<RoadGap> _gaps;
        private readonly double[] _others;

        private CrosswalkPlacer(RoadIndex index, RoadShape shape, int roadId, int exceptId)
        {
            _road = index.JunctionCache.FindRoad(roadId);
            _length = shape.Length;
            _gaps = index.GapsOf(roadId);
            _others = index.Network.Crosswalks.Where(other => other.RoadId == roadId && other.Id != exceptId)
                .Select(other => other.Distance).ToArray();
        }

        /// <param name="exceptId">動かしている横断歩道。なければ0。</param>
        /// <returns>道路がないか、形を作れなければ null。</returns>
        public static CrosswalkPlacer Create(RoadIndex index, int roadId, int exceptId)
        {
            RoadShape shape = index.Network.FindRoad(roadId) == null ? null : index.Shape(roadId);
            return shape == null ? null : new CrosswalkPlacer(index, shape, roadId, exceptId);
        }

        /// <param name="distance">横断歩道の真ん中の、道路の始点からの距離。</param>
        /// <param name="ignoresOthers">ほかの横断歩道を、ないものとするか。</param>
        public bool Fits(double distance, bool ignoresOthers = false)
        {
            if (!(distance >= 0 && distance <= _length))
            {
                return false;
            }

            double reach = ReachAt(distance) + FreeLength;
            return distance >= reach && distance <= _length - reach
                && _gaps.All(gap => distance <= gap.Start - reach || distance >= gap.End + reach)
                && (ignoresOthers || _others.All(other => Math.Abs(other - distance) >= reach + ReachAt(other)));
        }

        /// <summary>置ける所のうち、いちばん近い所。なければ null。</summary>
        public double? Nearest(double distance)
        {
            if (!Vec3.IsNumber(distance))
            {
                return null;
            }

            double from = Math.Max(0, Math.Min(_length, distance));
            if (Fits(from))
            {
                return from;
            }

            for (double away = SearchStep; away <= _length + SearchStep; away += SearchStep)
            {
                foreach (double side in new[] { -away, away })
                {
                    if (Fits(from + side))
                    {
                        return Closest(from + side, from);
                    }
                }
            }

            return null;
        }

        /// <summary>置ける所から、置けない所へ、ぎりぎりまで近づける。</summary>
        private double Closest(double fits, double blocked)
        {
            for (int i = 0; i < Halvings; i++)
            {
                double middle = (fits + blocked) / 2;
                if (Fits(middle))
                {
                    fits = middle;
                }
                else
                {
                    blocked = middle;
                }
            }

            return fits;
        }

        /// <summary>真ん中から、停止線の外側の端まで。</summary>
        private double ReachAt(double center) =>
            MarkSizes.CrosswalkWidthOn(_road.LayoutAt(center)) / 2 + MarkSizes.StopLineGap + MarkSizes.StopLine;
    }
}
