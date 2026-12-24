using System;
using System.Collections.Generic;
using System.Linq;
using RoadGenerator.Core;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine.UIElements;

namespace RoadGenerator.UnityEditorTools
{
    /// <summary>選んだ道路をまとめて整える欄。見本を見ている間は、その設定と「決める」「やめる」を出す。</summary>
    public static class TidyPanel
    {
        private const long RefreshInterval = 200;

        private static readonly TidyKind[] Kinds = (TidyKind[])Enum.GetValues(typeof(TidyKind));

        /// <param name="findTool">今使っている道具を返す。なければ null。</param>
        public static VisualElement Create(Func<RoadDrawingTool> findTool)
        {
            RoadDrawingSettings settings = RoadDrawingSettings.instance;
            var root = new VisualElement { style = { marginBottom = 6, width = 260 } };

            var choices = new VisualElement();
            var buttons = new VisualElement { style = { flexDirection = FlexDirection.Row, flexWrap = Wrap.Wrap } };

            var reason = new Label { style = { whiteSpace = WhiteSpace.Normal } };
            choices.Add(buttons);
            choices.Add(reason);

            var preview = new VisualElement();
            var title = new Label { style = { unityFontStyleAndWeight = UnityEngine.FontStyle.Bold } };
            var shape = new PopupField<SlopeKind>(
                "坂の形", ((SlopeKind[])Enum.GetValues(typeof(SlopeKind))).ToList(), 0, DrawingText.Slope, DrawingText.Slope);
            var ease = new DoubleField("なだらかにする長さ（m、0で自動）") { name = "Ease", isDelayed = true };
            var rise = new DoubleField("真ん中を上げる高さ（m）") { name = "Rise", isDelayed = true };
            var gap = new DoubleField("間隔（m、0で自動）") { name = "Gap", isDelayed = true };
            var left = new Toggle("左に作る");
            var height = new DoubleField("高さの差（m）") { name = "Height", isDelayed = true };
            var reversed = new Toggle("逆向きにする");
            var type = new PopupField<string>("種類")
            {
                formatListItemCallback = id => DrawingText.InMenu(NameOfType(id)), formatSelectedValueCallback = NameOfType,
            };
            var grade = new Label { name = "Grade" };
            var graph = new GradeGraph();
            var error = new Label { style = { whiteSpace = WhiteSpace.Normal } };
            var ends = new VisualElement { style = { flexDirection = FlexDirection.Row } };
            ends.Add(new Button(() => Run(tidier => tidier.Decide())) { name = "Decide", text = "決める（Enter）" });
            ends.Add(new Button(() => Run(tidier => tidier.Cancel())) { name = "Cancel", text = "やめる（Esc）" });
            foreach (VisualElement element in new VisualElement[]
                { title, shape, ease, rise, gap, left, height, reversed, type, grade, graph, error, ends })
            {
                preview.Add(element);
            }

            foreach (TidyKind kind in Kinds)
            {
                // 使えないボタンは文を出せないので、囲みのほうに付ける。
                var holder = new VisualElement { style = { width = Length.Percent(50) } };
                holder.Add(new Button(() => Run(tidier => tidier.Begin(kind)))
                {
                    name = $"{kind}", text = RoadTidier.NameOf(kind),
                });
                buttons.Add(holder);
            }

            root.Add(choices);
            root.Add(preview);

            shape.RegisterValueChangedCallback(change => Change(() => settings.Slope.Kind = change.newValue));
            ease.RegisterValueChangedCallback(change =>
                Change(() => settings.Slope.EaseLength = Math.Max(0, Clean(change.newValue))));
            rise.RegisterValueChangedCallback(change => Change(() => settings.Slope.Rise = Clean(change.newValue)));
            gap.RegisterValueChangedCallback(change =>
                Change(() => settings.Copy.Gap = Math.Max(0, Clean(change.newValue))));
            left.RegisterValueChangedCallback(change => Change(() => settings.IsCopyOnLeft = change.newValue));
            height.RegisterValueChangedCallback(change => Change(() => settings.Copy.Height = Clean(change.newValue)));
            reversed.RegisterValueChangedCallback(change => Change(() => settings.Copy.IsReversed = change.newValue));
            type.RegisterValueChangedCallback(change => Change(() => settings.Copy.TypeId = change.newValue));

            Show();
            root.schedule.Execute(Show).Every(RefreshInterval);
            return root;

            RoadDrawingTool Tool()
            {
                RoadDrawingTool tool = findTool();
                return tool != null && tool.Component != null && tool.Component.CanEdit && tool.Tidier != null
                    ? tool : null;
            }

            void Run(Action<RoadTidier> action)
            {
                RoadDrawingTool tool = Tool();
                if (tool != null)
                {
                    action(tool.Tidier);
                    tool.Refresh();
                    Show();
                }
            }

            void Change(Action change)
            {
                change();
                Run(_ => { });
            }

            void Show()
            {
                RoadDrawingTool tool = Tool();
                if (tool != null)
                {
                    tool.Selection.Prune(tool.Component.Network);
                    tool.Tidier.StopIfReselected();
                }

                bool isVisible = tool != null && !tool.Selection.IsEmpty;
                SetShown(root, isVisible);
                if (!isVisible)
                {
                    return;
                }

                RoadTidier tidier = tool.Tidier;
                SetShown(choices, tidier.Kind == null);
                SetShown(preview, tidier.Kind != null);
                if (tidier.Kind == null)
                {
                    ShowChoices(tidier);
                }
                else
                {
                    ShowPreview(tool, tidier.Kind.Value);
                }
            }

            void ShowChoices(RoadTidier tidier)
            {
                string[] reasons = Kinds.Select(tidier.WhyNot).ToArray();
                foreach ((TidyKind kind, string why) in Kinds.Zip(reasons, (kind, why) => (kind, why)))
                {
                    Button button = buttons.Q<Button>($"{kind}");
                    button.SetEnabled(why == "");
                    button.parent.tooltip = why;
                }

                reason.text = reasons.Contains("") ? "" : reasons[0];
                SetShown(reason, reason.text != "");
            }

            void ShowPreview(RoadDrawingTool tool, TidyKind kind)
            {
                title.text = RoadTidier.NameOf(kind);
                bool isSlope = kind == TidyKind.Slope;
                SlopePlan slope = settings.Slope;
                shape.SetValueWithoutNotify(slope.Kind);
                ShowNumber(ease, slope.EaseLength);
                ShowNumber(rise, slope.Rise);
                SetShown(shape, isSlope);
                SetShown(ease, isSlope && (slope.Kind == SlopeKind.EaseEnds || slope.Kind == SlopeKind.MatchNeighbours));
                SetShown(rise, isSlope && slope.Kind == SlopeKind.Hill);

                ShowNumber(gap, tool.Tidier.CopyGap);
                left.SetValueWithoutNotify(settings.IsCopyOnLeft);
                ShowNumber(height, settings.Copy.Height);
                reversed.SetValueWithoutNotify(settings.Copy.IsReversed);
                type.choices = RoadDrawingSettings.TypesOf(tool.Component).Select(item => item.Id).Prepend("").ToList();
                type.SetValueWithoutNotify(settings.Copy.TypeId);
                foreach (VisualElement field in new VisualElement[] { gap, left, height, reversed, type })
                {
                    SetShown(field, kind == TidyKind.Copy);
                }

                grade.text = DrawingText.GradeChange(tool.Tidier.Before, tool.Tidier.After);
                graph.Show(tool.Tidier.Before, tool.Tidier.After);
                SetShown(grade, grade.text != "");
                SetShown(graph, grade.text != "");
                error.text = DrawingText.Error(tool.Tidier.Preview.Error);
                SetShown(error, error.text != "");
            }

            string NameOfType(string id)
            {
                RoadDrawingTool tool = Tool();
                return string.IsNullOrEmpty(id) || tool == null
                    ? "元と同じ"
                    : RoadDrawingSettings.TypesOf(tool.Component).FirstOrDefault(item => item.Id == id)?.Name ?? id;
            }
        }

        private static void SetShown(VisualElement element, bool isShown) =>
            element.style.display = isShown ? DisplayStyle.Flex : DisplayStyle.None;

        /// <summary>入力している途中の文字は、書き直さずに残す。</summary>
        private static void ShowNumber(DoubleField field, double value)
        {
            if (!(field.focusController?.focusedElement is VisualElement focused) || !field.Contains(focused))
            {
                field.SetValueWithoutNotify(value);
            }
        }

        private static double Clean(double value) => double.IsNaN(value) || double.IsInfinity(value) ? 0 : value;
    }
}
