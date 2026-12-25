using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using RoadGenerator.Core;

namespace RoadGenerator.UnityEditorTools.Tests
{
    public class DrawingTextTests
    {
        private static IEnumerable<SnapKind> SnapKinds() =>
            Enum.GetValues(typeof(SnapKind)).Cast<SnapKind>().Where(kind => kind != SnapKind.None);

        private static IEnumerable<RoadWarningKind> WarningKinds() =>
            Enum.GetValues(typeof(RoadWarningKind)).Cast<RoadWarningKind>();

        [Test]
        public void EverySnap_HasItsOwnName()
        {
            string[] names = SnapKinds().Select(kind => DrawingText.Snap(kind, SnapKind.None)).ToArray();
            Assert.That(names, Is.Unique);
            Assert.That(names, Has.None.Empty);
        }

        [Test]
        public void TwoSnaps_AreJoined()
        {
            Assert.That(DrawingText.Snap(SnapKind.Straight, SnapKind.SameLength), Is.EqualTo("まっすぐ と 前と同じ長さ"));
            Assert.That(DrawingText.Snap(SnapKind.Extension, SnapKind.Extension), Is.EqualTo("延長線 と 延長線"));
            Assert.That(DrawingText.Snap(SnapKind.None, SnapKind.None), Is.Empty);
        }

        [TestCaseSource(nameof(WarningKinds))]
        public void EveryWarning_HasAText(RoadWarningKind kind) =>
            Assert.That(DrawingText.Warning(new RoadWarning(kind, 10, 12, 60)), Is.Not.Empty);

        [Test]
        public void Warnings_ShowTheNumbers()
        {
            Assert.That(DrawingText.Warning(new RoadWarning(RoadWarningKind.SmallRadius, 0, 12, 60)),
                Is.EqualTo("半径 12.0 m は目安の 60 m より小さい"));
            Assert.That(DrawingText.Warning(new RoadWarning(RoadWarningKind.SteepGrade, 0, 0.09, 0.07)),
                Is.EqualTo("勾配 9.0 % は目安の 7 % より急"));
        }

        [TestCase(RoadWarningKind.ManyMouths, 5, 4, "道路が5本集まっている（目安は4本まで）")]
        [TestCase(RoadWarningKind.SharpCrossing, 45 * Math.PI / 180, Math.PI / 3,
            "交わる角度 45度 は目安の60度より小さい")]
        [TestCase(RoadWarningKind.TooSharpCrossing, 0, 15 * Math.PI / 180,
            "交わる角度が15度より小さいので、交差点にしない")]
        [TestCase(RoadWarningKind.SteepJunction, 0.04, 0.025, "交差点のそばの勾配 4.0 % は目安の2.5 % より急")]
        [TestCase(RoadWarningKind.LowClearance, 3.2, 4.5, "上の道路との間が 3.2 m しかない（目安は4.5 m）")]
        [TestCase(RoadWarningKind.ShortCorner, 0, 0, "道路が短く、角を小さくした")]
        [TestCase(RoadWarningKind.HeightMismatch, 0.12, 0, "交わる道路の高さが 0.12 m ずれている")]
        [TestCase(RoadWarningKind.NoRoomForEquipment, 0, 0, "道路が短く、横断歩道、停止線、「止まれ」の一部が入らない")]
        [TestCase(RoadWarningKind.HiddenCrosswalk, 0, 0, "交差点か道路の端に近く、横断歩道を描けない")]
        public void JunctionWarnings_ShowTheNumbers(RoadWarningKind kind, double value, double limit, string text) =>
            Assert.That(DrawingText.Warning(new RoadWarning(kind, 0, value, limit)), Is.EqualTo(text));

        [Test]
        public void Label_ShowsWhatMatters()
        {
            DrawingPreview preview = Preview(new Vec3(38.97, 1.35, 22.5), new Vec3(-50, 0, 0), new Vec3(0, 0, 0));
            Assert.That(DrawingText.Label(preview, 2), Is.EqualTo(
                $"45.0 m  左 30°  半径 {preview.Radius:F1} m  上り 3.0 %  高さ +2 m"));

            preview = Preview(new Vec3(38.97, -1.35, -22.5), new Vec3(-50, 0, 0), new Vec3(0, 0, 0));
            Assert.That(DrawingText.Label(preview, -1), Is.EqualTo(
                $"45.0 m  右 30°  半径 {preview.Radius:F1} m  下り 3.0 %  高さ -1 m"));
        }

        [Test]
        public void Label_LeavesOutWhatIsPlain()
        {
            Assert.That(
                DrawingText.Label(Preview(new Vec3(45, 0, 0), new Vec3(0, 0, 0)), 0), Is.EqualTo("45.0 m"));
            Assert.That(DrawingText.Label(null, 2), Is.EqualTo("高さ +2 m"));
            Assert.That(DrawingText.Label(null, 0), Is.Empty);
        }

        private static DrawingPreview Preview(Vec3 aim, params Vec3[] points) => RoadDrawing.Preview(
            new RoadNetwork(), new RoadTypeLibrary(StandardRoadTypes.All),
            new RoadDraft { TypeId = RoadTestScene.City, Points = points.ToList() }, aim);
    }
}
