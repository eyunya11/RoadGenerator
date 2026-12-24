using System;
using System.Collections.Generic;
using System.Linq;
using RoadGenerator.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace RoadGenerator.UnityEditorTools
{
    /// <summary>道路の断面の図。上に、上から見た道路。下に、切り口と帯の幅。帯をクリックして選べる。</summary>
    public sealed class SectionDiagram : VisualElement
    {
        /// <summary>図の左右に空ける幅（画素）。</summary>
        public const float Margin = 8;

        // 上からの位置（画素）。
        private const float PlanTop = 6;
        private const float PlanBottom = 96;
        private const float CutTop = 104;
        private const float CutBottom = 160;
        private const float Height = 180;

        private const float FontSize = 10;
        private const float NumberWidth = 26;

        /// <summary>切り口の高さは、幅と同じ縮尺だと段差が見えないので、強調する。</summary>
        private const float Emphasis = 3;

        private static readonly Color TextColor = new Color(0.85f, 0.85f, 0.85f);
        private static readonly Color SelectedColor = new Color(1, 0.6f, 0.1f);

        // 破線は、それと分かるように、2つに切って描く。
        private static readonly (float From, float To)[] Dashes = { (0.1f, 0.4f), (0.6f, 0.9f) };

        private RoadSection _section;
        private SectionLayout _layout;
        private int _selected;

        public SectionDiagram()
        {
            style.height = Height;
            style.backgroundColor = new Color(0.16f, 0.16f, 0.16f);
            generateVisualContent += Draw;
            RegisterCallback<PointerDownEvent>(press =>
            {
                int band = press.button == 0 ? BandAt(press.localPosition.x) : -1;
                if (band >= 0)
                {
                    BandClicked?.Invoke(band);
                }
            });
        }

        /// <summary>帯がクリックされたとき。左からの番号を渡す。</summary>
        public event Action<int> BandClicked;

        /// <param name="section">形を作れない断面なら、何も描かない。</param>
        /// <param name="selected">選んでいる帯の番号。</param>
        public void Show(RoadSection section, int selected)
        {
            _section = section;
            _layout = section.IsValid ? SectionLayout.Build(section, true) : null;
            _selected = selected;
            MarkDirtyRepaint();
        }

        /// <returns>左から数えた帯の番号。帯の外なら −1。</returns>
        public int BandAt(float x)
        {
            for (int i = 0; _layout != null && i < _section.Bands.Count; i++)
            {
                if (x >= ToX(_layout.BandEdges[i]) && x < ToX(_layout.BandEdges[i + 1]))
                {
                    return i;
                }
            }

            return -1;
        }

        private static Color ColorOf(SurfaceKind surface) => surface switch
        {
            SurfaceKind.Asphalt => new Color(0.32f, 0.32f, 0.34f),
            SurfaceKind.WhiteLine => new Color(0.95f, 0.95f, 0.93f),
            SurfaceKind.OrangeLine => new Color(0.95f, 0.58f, 0.15f),
            SurfaceKind.Kerb => new Color(0.75f, 0.74f, 0.71f),
            SurfaceKind.Sidewalk => new Color(0.62f, 0.58f, 0.52f),
            SurfaceKind.Median => new Color(0.42f, 0.52f, 0.3f),
            SurfaceKind.Gutter => new Color(0.5f, 0.53f, 0.55f),
            _ => new Color(0.45f, 0.42f, 0.38f),
        };

        private float PixelsPerMetre() =>
            (contentRect.width - 2 * Margin) / (float)(_layout.LeftWidth + _layout.RightWidth);

        private float ToX(double offset) => Margin + (float)(_layout.LeftWidth - offset) * PixelsPerMetre();

        private void Draw(MeshGenerationContext context)
        {
            if (_layout == null || !(contentRect.width > 2 * Margin))
            {
                return;
            }

            Painter2D painter = context.painter2D;
            SectionStrip[] strips = _layout.Strips.Where(strip => strip.LeftOffset > strip.RightOffset).ToArray();
            foreach (SectionStrip strip in strips)
            {
                DrawFromAbove(painter, strip);
            }

            DrawDirections(painter);
            DrawCut(context, strips);
            DrawNumbers(context);
            if (_selected >= 0 && _selected < _section.Bands.Count)
            {
                DrawSelection(painter);
            }
        }

        private void DrawFromAbove(Painter2D painter, SectionStrip strip)
        {
            float left = ToX(strip.LeftOffset);
            float right = ToX(strip.RightOffset);
            Fill(
                painter, ColorOf(strip.IsDashed ? SurfaceKind.Asphalt : strip.Surface),
                new Vector2(left, PlanTop), new Vector2(right, PlanTop),
                new Vector2(right, PlanBottom), new Vector2(left, PlanBottom));
            foreach ((float from, float to) in strip.IsDashed ? Dashes : Array.Empty<(float From, float To)>())
            {
                float top = Mathf.Lerp(PlanTop, PlanBottom, from);
                float bottom = Mathf.Lerp(PlanTop, PlanBottom, to);
                Fill(
                    painter, ColorOf(strip.Surface),
                    new Vector2(left, top), new Vector2(right, top),
                    new Vector2(right, bottom), new Vector2(left, bottom));
            }
        }

        /// <summary>車線の進む向き。図の上が、道路の終点側。</summary>
        private void DrawDirections(Painter2D painter)
        {
            const float middle = (PlanTop + PlanBottom) / 2;
            for (int i = 0; i < _section.Bands.Count; i++)
            {
                SectionBand band = _section.Bands[i];
                if (band.Kind != BandKind.Lane)
                {
                    continue;
                }

                float x = (ToX(_layout.BandEdges[i]) + ToX(_layout.BandEdges[i + 1])) / 2;
                DrawLine(painter, TextColor, new Vector2(x, middle - 14), new Vector2(x, middle + 14));
                if (band.Direction != LaneDirection.Backward)
                {
                    DrawLine(
                        painter, TextColor, new Vector2(x - 4, middle - 8), new Vector2(x, middle - 14),
                        new Vector2(x + 4, middle - 8));
                }

                if (band.Direction != LaneDirection.Forward)
                {
                    DrawLine(
                        painter, TextColor, new Vector2(x - 4, middle + 8), new Vector2(x, middle + 14),
                        new Vector2(x + 4, middle + 8));
                }
            }
        }

        private void DrawCut(MeshGenerationContext context, SectionStrip[] strips)
        {
            double[] heights = strips.SelectMany(strip => new[] { strip.LeftHeight, strip.RightHeight }).ToArray();
            double lowest = heights.Min();
            float ground = CutBottom - 10;
            float usual = PixelsPerMetre() * Emphasis;
            double range = heights.Max() - lowest;
            float scale = range > 0 ? Mathf.Min(usual, (ground - CutTop) / (float)range) : usual;
            foreach (SectionStrip strip in strips)
            {
                Fill(
                    context.painter2D, ColorOf(strip.Surface),
                    new Vector2(ToX(strip.LeftOffset), ToY(strip.LeftHeight)),
                    new Vector2(ToX(strip.RightOffset), ToY(strip.RightHeight)),
                    new Vector2(ToX(strip.RightOffset), CutBottom), new Vector2(ToX(strip.LeftOffset), CutBottom));
            }

            float ToY(double height) => ground - (float)(height - lowest) * scale;
        }

        private void DrawNumbers(MeshGenerationContext context)
        {
            for (int i = 0; i < _section.Bands.Count; i++)
            {
                float left = ToX(_layout.BandEdges[i]);
                float right = ToX(_layout.BandEdges[i + 1]);
                if (right - left >= NumberWidth)
                {
                    string text = _section.Bands[i].Width.ToString("F2");
                    float width = text.Length * FontSize * 0.55f;
                    context.DrawText(
                        text, new Vector2((left + right - width) / 2, CutBottom + 3), FontSize, TextColor);
                }
            }
        }

        private void DrawSelection(Painter2D painter)
        {
            float left = ToX(_layout.BandEdges[_selected]);
            float right = ToX(_layout.BandEdges[_selected + 1]);
            DrawLine(
                painter, SelectedColor, new Vector2(left, PlanTop - 2), new Vector2(right, PlanTop - 2),
                new Vector2(right, CutBottom + 2), new Vector2(left, CutBottom + 2), new Vector2(left, PlanTop - 2));
        }

        private static void Fill(Painter2D painter, Color color, params Vector2[] points)
        {
            painter.fillColor = color;
            Trace(painter, points);
            painter.ClosePath();
            painter.Fill();
        }

        private static void DrawLine(Painter2D painter, Color color, params Vector2[] points)
        {
            painter.strokeColor = color;
            painter.lineWidth = 2;
            Trace(painter, points);
            painter.Stroke();
        }

        private static void Trace(Painter2D painter, IReadOnlyList<Vector2> points)
        {
            painter.BeginPath();
            painter.MoveTo(points[0]);
            foreach (Vector2 point in points.Skip(1))
            {
                painter.LineTo(point);
            }
        }
    }
}
