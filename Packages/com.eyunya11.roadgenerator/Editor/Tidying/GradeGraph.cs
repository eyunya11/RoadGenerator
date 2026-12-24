using System;
using System.Linq;
using RoadGenerator.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace RoadGenerator.UnityEditorTools
{
    /// <summary>道路に沿った高さのグラフ。今の高さは灰色、決めたあとの高さはオレンジの線。</summary>
    public sealed class GradeGraph : VisualElement
    {
        private const float Margin = 4;

        /// <summary>縦の幅（m）の下限。ほぼ平らな道路が、大きく波打って見えないようにする。</summary>
        private const double SmallestRange = 1;

        private static readonly Color BeforeColor = new Color(0.6f, 0.6f, 0.6f);
        private static readonly Color AfterColor = new Color(1, 0.6f, 0.1f);

        private readonly Label _top = new Label();
        private readonly Label _bottom = new Label();
        private RoadProfile _before;
        private RoadProfile _after;

        public GradeGraph()
        {
            style.height = 64;
            style.marginTop = 2;
            style.marginBottom = 2;
            style.backgroundColor = new Color(0, 0, 0, 0.35f);
            style.justifyContent = Justify.SpaceBetween;
            foreach (Label label in new[] { _top, _bottom })
            {
                label.style.fontSize = 9;
                label.style.color = BeforeColor;
                Add(label);
            }

            generateVisualContent += Draw;
        }

        /// <param name="before">なければ null。</param>
        /// <param name="after">なければ null。</param>
        public void Show(RoadProfile before, RoadProfile after)
        {
            if (before == _before && after == _after)
            {
                return;
            }

            _before = before;
            _after = after;
            (double lowest, double highest) = Range();
            _top.text = Profiles().Any() ? $"{highest:F1} m" : "";
            _bottom.text = Profiles().Any() ? $"{lowest:F1} m" : "";
            MarkDirtyRepaint();
        }

        private RoadProfile[] Profiles() => new[] { _before, _after }.Where(profile => profile != null).ToArray();

        private (double Lowest, double Highest) Range()
        {
            double[] heights = Profiles().SelectMany(profile => profile.Heights).DefaultIfEmpty(0).ToArray();
            double middle = (heights.Min() + heights.Max()) / 2;
            double half = Math.Max(SmallestRange, heights.Max() - heights.Min()) / 2;
            return (middle - half, middle + half);
        }

        private void Draw(MeshGenerationContext context)
        {
            Rect area = contentRect;
            RoadProfile[] profiles = Profiles();
            double length = profiles.Select(profile => profile.Length).DefaultIfEmpty(0).Max();
            if (length <= 0 || !(area.width > 2 * Margin) || !(area.height > 2 * Margin))
            {
                return;
            }

            (double lowest, double highest) = Range();
            DrawLine(_before, BeforeColor);
            DrawLine(_after, AfterColor);

            void DrawLine(RoadProfile profile, Color color)
            {
                if (profile == null)
                {
                    return;
                }

                Painter2D painter = context.painter2D;
                painter.strokeColor = color;
                painter.lineWidth = 2;
                painter.BeginPath();
                for (int i = 0; i < profile.Heights.Count; i++)
                {
                    var point = new Vector2(
                        Mathf.Lerp(area.xMin + Margin, area.xMax - Margin, (float)(profile.Distances[i] / length)),
                        Mathf.Lerp(
                            area.yMax - Margin, area.yMin + Margin,
                            (float)((profile.Heights[i] - lowest) / (highest - lowest))));
                    if (i == 0)
                    {
                        painter.MoveTo(point);
                    }
                    else
                    {
                        painter.LineTo(point);
                    }
                }

                painter.Stroke();
            }
        }
    }
}
