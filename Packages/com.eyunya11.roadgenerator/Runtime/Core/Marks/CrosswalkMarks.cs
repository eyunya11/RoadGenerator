using System;
using System.Collections.Generic;

namespace RoadGenerator.Core
{
    /// <summary>横断歩道の縞。</summary>
    internal static class CrosswalkMarks
    {
        /// <summary>縞の太さと、縞の間隔（m）。</summary>
        public const double Bar = 0.45;

        /// <summary>となりの縞までの、真ん中どうしの長さ（m）。</summary>
        public const double Step = 2 * Bar;

        /// <summary>車道の中央から左右へ、同じ間隔で並べる。向きは道路に沿わせる。</summary>
        /// <param name="startAt">中心線から左へ測った位置から、縞が始まる距離を決める。</param>
        /// <param name="width">縞の長さ。始点へ向かって伸ばすなら負。</param>
        /// <param name="left">縞の真ん中を置いてよい、中央から左への幅。</param>
        /// <param name="right">縞の真ん中を置いてよい、中央から右への幅。</param>
        public static IEnumerable<RoadMark> Create(
            RoadShape shape, Func<double, double> startAt, double width, double left, double right)
        {
            for (int i = (int)Math.Floor(left / Step); i >= -(int)Math.Floor(right / Step); i--)
            {
                double middle = i * Step;
                double start = startAt(middle);
                yield return Across(
                    shape, start, start + width, middle + Bar / 2, middle - Bar / 2, SurfaceKind.WhiteLine);
            }
        }

        /// <summary>道路に沿った範囲と、左右の位置で決まる四角。</summary>
        public static RoadMark Across(
            RoadShape shape, double start, double end, double left, double right, SurfaceKind surface)
        {
            PlanPoint near = shape.Plan.PointAt(start);
            PlanPoint far = shape.Plan.PointAt(end);
            return new RoadMark(near.Offset(left), near.Offset(right), far.Offset(right), far.Offset(left), surface);
        }
    }
}
