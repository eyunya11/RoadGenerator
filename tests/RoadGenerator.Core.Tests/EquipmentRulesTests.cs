using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace RoadGenerator.Core.Tests
{
    public class EquipmentRulesTests
    {
        // 口の書き方。C: 中央線、W: 両側の歩道、w: 片側の歩道、M: 主、X: 入る車線がない。
        [TestCase("CWM CWM CW CW", JunctionControl.Signal)]
        [TestCase("CM CM CW", JunctionControl.Signal)]
        [TestCase("CM CM Cw", JunctionControl.Signal)]
        [TestCase("CM CM C C", JunctionControl.Stop)]
        [TestCase("CWM CWM -", JunctionControl.Stop)]
        [TestCase("M M C", JunctionControl.Stop)]
        [TestCase("WM WM W W", JunctionControl.None)]
        public void Control_DependsOnCenterLines(string mouths, JunctionControl expected) =>
            Assert.That(EquipmentRules.ControlFor(Traits(mouths)), Is.EqualTo(expected));

        // 結果の書き方。c: 横断歩道、l: 停止線、s: 止まれ。
        [TestCase("CWM CWM CW CW", "cl cl cl cl")]
        [TestCase("CWM CWM C Cw", "cl cl l l")]
        [TestCase("CWMX CWM CW CWX", "c cl cl c")]
        [TestCase("CM CM C C", "- - ls ls")]
        [TestCase("CWM CWM W", "- - cls")]
        [TestCase("CWM CWM w", "- - ls")]
        [TestCase("CWM CWM WX", "- - c")]
        [TestCase("M M C", "- - ls")]
        [TestCase("C C M M", "- - ls ls")]
        [TestCase("CW CW WM WM", "- - cls cls")]
        [TestCase("WM WM W W", "- - - -")]
        public void Automatic(string mouths, string expected) => Check(mouths, null, expected);

        [TestCase("CWM CWM CW CW", JunctionControl.Stop, "- - cls cls")]
        [TestCase("CWM CWM CW CW", JunctionControl.None, "- - - -")]
        [TestCase("CWM CWM W", JunctionControl.Signal, "cl cl cl")]
        [TestCase("WM WM W W", JunctionControl.Stop, "- - cls cls")]
        public void ChosenControl_DecidesTheAutomaticPart(string mouths, JunctionControl control, string expected) =>
            Check(mouths, control, expected);

        // 変更の書き方。大文字: 付ける、小文字: 外す。
        [TestCase("CWM CWM CW CW", JunctionControl.Stop, "- - - c", "- - cls ls")]
        [TestCase("CWM CWM CW CW", JunctionControl.Signal, "S - - -", "cl cl cl cl")]
        [TestCase("CWM CWM CW CW", JunctionControl.None, "LS C - -", "l c - -")]
        [TestCase("CWM CWM W", JunctionControl.Stop, "CLS C ls", "cls c c")]
        [TestCase("CWMX CWM CW", JunctionControl.Stop, "CLS - -", "c - cls")]
        [TestCase("CM CM C", JunctionControl.Signal, "C l -", "cl - l")]
        public void Edits_WinOverTheRules(string mouths, JunctionControl control, string edits, string expected) =>
            Check(mouths, control, expected, edits.Split(' ').Select(EditOf).ToArray());

        private static void Check(
            string mouths, JunctionControl? control, string expected, IReadOnlyList<MouthEdit> edits = null)
        {
            IReadOnlyList<MouthTraits> traits = Traits(mouths);
            IReadOnlyList<MouthEquipment> found = EquipmentRules.Decide(
                traits, control ?? EquipmentRules.ControlFor(traits), edits ?? new MouthEdit[traits.Count]);
            Assert.That(string.Join(" ", found.Select(Name)), Is.EqualTo(expected));
        }

        private static string Name(MouthEquipment item)
        {
            string name = (item.HasCrosswalk ? "c" : "") + (item.HasStopLine ? "l" : "") + (item.HasStopSign ? "s" : "");
            return name == "" ? "-" : name;
        }

        private static MouthTraits[] Traits(string mouths) => mouths.Split(' ').Select(mouth => new MouthTraits
        {
            HasCenterLine = mouth.Contains('C'),
            HasSidewalk = mouth.Contains('W') || mouth.Contains('w'),
            HasBothSidewalks = mouth.Contains('W'),
            IsMain = mouth.Contains('M'),
            HasEntry = !mouth.Contains('X'),
        }).ToArray();

        private static MouthEdit EditOf(string text) => text == "-" ? null : new MouthEdit
        {
            Crosswalk = Choice(text, 'C'), StopLine = Choice(text, 'L'), StopSign = Choice(text, 'S'),
        };

        private static EquipmentChoice Choice(string text, char mark) =>
            text.Contains(mark) ? EquipmentChoice.On
            : text.Contains(char.ToLowerInvariant(mark)) ? EquipmentChoice.Off : EquipmentChoice.Auto;
    }
}
