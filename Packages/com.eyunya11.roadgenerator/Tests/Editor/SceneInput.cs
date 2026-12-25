using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace RoadGenerator.UnityEditorTools.Tests
{
    /// <summary>編集画面（Scene）に、マウスとキーの入力を送る。</summary>
    public sealed class SceneInput
    {
        private readonly Vector2 _offset;

        /// <summary>真上から、およそ150 m四方が見えるようにする。</summary>
        public SceneInput()
        {
            View = EditorWindow.GetWindow<SceneView>();

            // 右下に出る道具の欄が、テストで指す所に重ならない大きさにする。
            View.position = new Rect(50, 50, 1300, 900);
            View.in2DMode = false;
            Look(Quaternion.Euler(90, 0, 0));

            // 窓の中での位置と、道具に届く位置は、見出しの分だけずれている。
            Vector2 received = Vector2.zero;
            SceneView.duringSceneGui += Receive;
            var sent = new Vector2(300, 300);
            Send(new Event { type = EventType.MouseMove, mousePosition = sent });
            SceneView.duringSceneGui -= Receive;
            _offset = sent - received;

            void Receive(SceneView view)
            {
                if (Event.current.type == EventType.MouseMove)
                {
                    received = Event.current.mousePosition;
                }
            }
        }

        public SceneView View { get; }

        public void Look(Quaternion rotation, float height = 0)
        {
            View.LookAt(new Vector3(40, height, 20), rotation, 60, false, true);

            // カメラは、次に画面が動いたときに向きが変わる。
            Repaint();
        }

        public Vector2 PositionOf(Vector3 world)
        {
            Vector3 screen = View.camera.WorldToScreenPoint(world);
            return new Vector2(screen.x, View.camera.pixelHeight - screen.y) / EditorGUIUtility.pixelsPerPoint;
        }

        public void Click(Vector3 world, EventModifiers modifiers = EventModifiers.None, int count = 1) =>
            Drag(PositionOf(world), PositionOf(world), 0, modifiers, count);

        /// <summary>道具の欄の部品をクリックする。</summary>
        public void Click(VisualElement element)
        {
            // 欄の部品の位置は、窓の左上から測る。
            Vector2 position = element.worldBound.center;
            Send(new Event { type = EventType.MouseMove, mousePosition = position });
            Send(new Event { type = EventType.MouseDown, mousePosition = position, clickCount = 1 });
            Send(new Event { type = EventType.MouseUp, mousePosition = position, clickCount = 1 });
        }

        public void RightClick(Vector3 world) => Drag(PositionOf(world), PositionOf(world), 1);

        public void Move(Vector3 world, EventModifiers modifiers = EventModifiers.None) =>
            Mouse(EventType.MouseMove, PositionOf(world), 0, modifiers, 0);

        public void Drag(
            Vector2 from, Vector2 to, int button, EventModifiers modifiers = EventModifiers.None, int count = 1)
        {
            Mouse(EventType.MouseMove, from, button, modifiers, 0);
            Mouse(EventType.MouseDown, from, button, modifiers, count);
            if (from != to)
            {
                Mouse(EventType.MouseDrag, (from + to) / 2, button, modifiers, 0);
                Mouse(EventType.MouseDrag, to, button, modifiers, 0);
            }

            Mouse(EventType.MouseUp, to, button, modifiers, count);
        }

        public void Key(KeyCode key, EventModifiers modifiers = EventModifiers.None)
        {
            Send(new Event { type = EventType.KeyDown, keyCode = key, modifiers = modifiers });
            Send(new Event { type = EventType.KeyUp, keyCode = key, modifiers = modifiers });
        }

        public void Command(string name)
        {
            Send(new Event { type = EventType.ValidateCommand, commandName = name });
            Send(new Event { type = EventType.ExecuteCommand, commandName = name });
        }

        public void Repaint() => Send(new Event { type = EventType.Repaint });

        public void Press(Vector3 world) => Press(PositionOf(world));

        public void Press(Vector2 position, EventModifiers modifiers = EventModifiers.None)
        {
            Mouse(EventType.MouseMove, position, 0, modifiers, 0);
            Mouse(EventType.MouseDown, position, 0, modifiers, 1);
        }

        /// <summary>押したまま動かす。</summary>
        public void Pull(Vector2 position, EventModifiers modifiers = EventModifiers.None) =>
            Mouse(EventType.MouseDrag, position, 0, modifiers, 0);

        public void Release(Vector2 position, EventModifiers modifiers = EventModifiers.None) =>
            Mouse(EventType.MouseUp, position, 0, modifiers, 1);

        public void Release(Vector3 world, EventModifiers modifiers) => Release(PositionOf(world), modifiers);

        private void Mouse(EventType type, Vector2 position, int button, EventModifiers modifiers, int count) =>
            Send(new Event
            {
                type = type, mousePosition = position + _offset, button = button, modifiers = modifiers,
                clickCount = count,
            });

        private void Send(Event input) => View.SendEvent(input);
    }
}
