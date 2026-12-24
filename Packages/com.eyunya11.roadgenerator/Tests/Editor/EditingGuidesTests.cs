using System;
using System.Linq;
using NUnit.Framework;
using RoadGenerator.Core;
using RoadGenerator.UnityRuntime;
using UnityEngine;
using UnityEngine.TestTools;

namespace RoadGenerator.UnityEditorTools.Tests
{
    public class EditingGuidesTests : RoadEditingFixture
    {
        private RoadDrawingTool Active => RoadDrawingTool.Active;

        [Test]
        public void EveryGrip_HasAHint()
        {
            string[] hints = ((GripKind[])Enum.GetValues(typeof(GripKind))).Select(DrawingText.GripHint).ToArray();
            Assert.That(hints, Has.None.Empty);
        }

        [Test]
        public void DragLabel_ShowsTheLengthsAroundACorner()
        {
            Use(RoadTestScene.Network(
                RoadTestScene.City, new Vec3(0, 0, 0), new Vec3(50, 0, 0), new Vec3(50, 0, 30)));
            RoadGrip corner = Grip(GripKind.Corner);
            string label = LabelOf(corner, new Vec3(45, 0, 0));

            Assert.That(label, Does.StartWith("元の向き\n前 45.0 m  後 30.4 m  半径 "));
        }

        [Test]
        public void DragLabel_ShowsTheLengthOfAnEnd()
        {
            RoadGrip end = RoadGripFinder.GripsOf(Component.Index, RoadId, new RoadSelection()).Last();
            Assert.That(
                LabelOf(end, new Vec3(50, 0, 45)), Is.EqualTo("元の向き\n45.0 m"));
        }

        [Test]
        public void DragLabel_ShowsTheRadius()
        {
            RoadGrip curve = Pressed(Middle());
            Assert.That(curve.Kind, Is.EqualTo(GripKind.Curve));
            Vec3 half = curve.Position + new Vec3((50 - curve.Position.X) / 2, 0, -curve.Position.Z / 2);
            Assert.That(LabelOf(curve, half), Does.Match(@"^半径 \d+\.0 m$"));

            var outside = new Vec3(curve.Position.X * 2 - 50, 0, curve.Position.Z * 2);
            Assert.That(LabelOf(curve, outside), Does.Match(@"^半径 \d+\.\d m（いつも最大）$"));
        }

        [Test]
        public void DragLabel_ShowsHowFarTheGroupMoved()
        {
            Active.Selection.SelectRoad(Component.Network, RoadId);
            Active.Selection.Toggle(Component.Network, RoadPointId.Node(Road.StartNodeId));
            RoadGrip corner = Grip(GripKind.Corner);
            Assert.That(LabelOf(corner, corner.Position + new Vec3(12, 0, 0)), Is.EqualTo("12.0 m"));
        }

        [Test]
        public void DragLabel_ExplainsARefusal()
        {
            Use(RoadTestScene.Network(RoadTestScene.City, new Vec3(0, 0, 0), new Vec3(50, 0, 0)));
            RoadGrip end = RoadGripFinder.GripsOf(Component.Index, RoadId, new RoadSelection()).Last();
            Assert.That(
                LabelOf(end, new Vec3(0.1, 0, 0)), Is.EqualTo("短すぎて道路を作れません"));
        }

        [TestCase("hover")]
        [TestCase("selected")]
        [TestCase("handles")]
        [TestCase("corner")]
        [TestCase("end")]
        [TestCase("group")]
        [TestCase("box")]
        [TestCase("heights")]
        [TestCase("tidying")]
        [TestCase("broken")]
        public void Repaint_LeavesNoErrors(string state)
        {
            switch (state)
            {
                case "hover":
                    Input.Move(new Vector3(6, 0, 0));
                    Assert.That(Active.Hover.Kind, Is.EqualTo(GripKind.Line));
                    break;
                case "selected":
                    Input.Click(new Vector3(6, 0, 0), EventModifiers.Shift);
                    break;
                case "handles":
                    Component.Edit(editor => RoadEditing.BeginFree(editor, RoadPointId.Corner(RoadId, 0)));
                    Input.Click(Corner);
                    break;
                case "corner":
                    Pull(Corner, new Vector3(60, 0, 5));
                    break;
                case "end":
                    Pull(End, new Vector3(50, 0, 50));
                    break;
                case "group":
                    Input.Click(new Vector3(6, 0, 0), EventModifiers.Shift);
                    Input.Click(Corner, EventModifiers.Shift);
                    Pull(new Vector3(6, 0, 0), new Vector3(9, 0, 7));
                    Assert.That(Active.DragPreview.RoadId, Is.Zero);
                    break;
                case "box":
                    Input.Press(Input.PositionOf(new Vector3(70, 0, -20)), EventModifiers.Shift);
                    Input.Pull(Input.PositionOf(new Vector3(30, 0, 60)), EventModifiers.Shift);
                    break;
                case "heights":
                    RoadDrawingSettings.instance.Slope.Kind = SlopeKind.Hill;
                    Active.Selection.SelectRoad(Component.Network, RoadId);
                    Active.Tidier.Begin(TidyKind.Slope);
                    Active.Tidier.Decide();
                    Assert.That(Road.Heights, Is.Not.Empty);
                    break;
                case "tidying":
                    RoadDrawingSettings.instance.Slope.Kind = SlopeKind.Hill;
                    RoadDrawingSettings.instance.Slope.Rise = 20;
                    Active.Selection.SelectRoad(Component.Network, RoadId);
                    Active.Tidier.Begin(TidyKind.Slope);
                    Assert.That(Active.Tidier.Preview.Warnings, Is.Not.Empty);
                    break;
                case "broken":
                    Active.Selection.SelectRoad(Component.Network, RoadId);
                    Road.TypeId = "なし";
                    Road.EndNodeId = 99;
                    Component.RebuildAll();
                    Input.Move(new Vector3(6, 0, 0));
                    break;
            }

            Input.Repaint();
            Input.Repaint();
            LogAssert.NoUnexpectedReceived();
            Assert.That(Active != null);
        }

        private RoadGrip Grip(GripKind kind) => RoadGripFinder
            .GripsOf(Component.Index, RoadId, new RoadSelection()).First(grip => grip.Kind == kind);

        private RoadGrip Pressed(Vector3 position)
        {
            Input.Move(position);
            return Active.Hover;
        }

        private string LabelOf(RoadGrip grip, Vec3 to)
        {
            SnapResult snap = grip.Kind == GripKind.Curve ? null : RoadSnapper.SnapDragged(
                Component.Index,
                new SnapQuery
                {
                    Ray = new Ray3(to + new Vec3(0, 100, 0), new Vec3(0, -1, 0)), Ground = to, Reach = 1,
                },
                grip);
            EditPreview preview = RoadEditing.Preview(
                Component.Network, Component.TypeSource,
                editor => RoadEditing.Drag(editor, grip, Active.Selection, to, false));
            return DrawingText.DragLabel(preview, grip, snap, to - grip.Position);
        }
    }
}
