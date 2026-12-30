using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace Studio.PyDemo
{
    public sealed class StudioTimeLab : MonoBehaviour
    {
        public StudioTimeLabSettings Settings;
        public Camera View;
        public TimeLabSimulation Lab { get; private set; }
        public bool Escaped { get; private set; }
        TimeLabRoom room;
        InputAction point;
        InputAction press;
        InputAction move;
        float clock;
        int target = -1;
        int hovered = -1;
        bool back;
        GUIStyle label;
        string status;
        int previous = -1;

        public void PlaceCamera()
        {
            View.orthographic = true;
            View.transform.rotation = Quaternion.Euler(Settings.Pitch, 0, 0);
            View.transform.position = Settings.Focus - View.transform.forward * 40;
            FrameRoom(View);
            View.clearFlags = CameraClearFlags.SolidColor;
            View.backgroundColor = Settings.Ink;
        }

        void BeginCamera(ScriptableRenderContext context, Camera camera) => FrameRoom(camera);

        void FrameRoom(Camera camera)
        {
            if (camera == View) View.orthographicSize = Settings.HalfWidth / Mathf.Min(camera.aspect, 16f / 9);
        }

        void OnEnable()
        {
            if (!Settings || !Settings.Paint || !View)
            {
                Debug.LogError("Assign Time Lab settings, paint and camera before pressing Play.", this);
                return;
            }
            PlaceCamera();
            Lab = new TimeLabSimulation(Settings.Physics);
            room = new TimeLabRoom(transform, Settings, Lab);
            point = Settings.Point?.action?.Clone();
            press = Settings.Press?.action?.Clone();
            move = Settings.Move?.action?.Clone();
            RenderPipelineManager.beginCameraRendering += BeginCamera;
            point?.Enable();
            press?.Enable();
            move?.Enable();
            Draw();
        }

        void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= BeginCamera;
            point?.Disable();
            press?.Disable();
            move?.Disable();
            point?.Dispose();
            press?.Dispose();
            move?.Dispose();
            point = press = move = null;
            room?.Dispose();
            room = null;
            Lab?.Dispose();
            Lab = null;
            Escaped = false;
            clock = 0;
            target = hovered = previous = -1;
            back = false;
        }

        public int Pick(Vector2 mouse)
        {
            int best = -1;
            float distance = float.MaxValue;
            for (int i = Lab.Rock; i <= Lab.Last; i++)
            {
                if (!Lab.Selectable(i)) continue;
                Vector2 p = View.WorldToScreenPoint(TimeLabRoom.Point(Lab.PoseOf(i).pos));
                float reach = i == Lab.Rock ? Settings.Physics.Radius : Settings.PickRadius;
                float d = (p - mouse).magnitude * (2 * View.orthographicSize / View.pixelHeight) / reach;
                if (d > 1 || d >= distance) continue;
                best = i;
                distance = d;
            }
            return best;
        }

        void Update()
        {
            if (Lab == null) return;
            PlaceCamera();
            var keys = Keyboard.current;
            if (keys != null && keys[Settings.Reset].wasPressedThisFrame)
            {
                Lab.Dispose();
                Lab = new TimeLabSimulation(Settings.Physics);
                clock = 0;
                target = -1;
            }
            hovered = point == null ? -1 : Pick(point.ReadValue<Vector2>());
            bool reverse = keys != null && keys[Settings.Rewind].isPressed;
            back = reverse && (keys[Settings.Room].isPressed || keys[Key.RightShift].isPressed);
            if (!reverse || back) target = -1;
            else if (target < 0) target = hovered;
            if (!reverse)
            {
                if (keys != null && keys[Settings.Freeze].wasPressedThisFrame) Lab.Freeze(hovered);
                if (keys != null && keys[Settings.Ghost].wasPressedThisFrame) Lab.Ghost();
                if (press != null && press.WasPressedThisFrame()) Lab.Hit(hovered);
            }
            Vector2 direction = move == null ? Vector2.zero : move.ReadValue<Vector2>();
            float dt = Lab.World.FixedDelta;
            clock = Mathf.Min(clock + Time.deltaTime, Settings.MaxSteps * dt);
            while (clock >= dt)
            {
                if (back) Lab.Back();
                else Lab.Step(target, direction.x, direction.y);
                clock -= dt;
            }
            Draw();
        }

        void Draw()
        {
            var lab = Lab;
            Span<Py.Pose> bodies = stackalloc Py.Pose[lab.Last - lab.Rock + 1];
            Span<Py.Pose> echoes = stackalloc Py.Pose[TimeLabSimulation.RoomEchoCount];
            uint visible = lab.CopyRoomFrame(back, bodies, echoes);
            var offset = TimeLabRoom.Point(bodies[lab.Player - lab.Rock].pos) - Settings.Exit;
            offset.y = 0;
            Escaped = offset.magnitude < Settings.ExitRadius;
            room.Draw(lab, hovered, bodies, echoes, visible);
        }

        void OnGUI()
        {
            if (Lab == null) return;
            label ??= new GUIStyle(GUI.skin.box) { alignment = TextAnchor.MiddleCenter, richText = true };
            label.fontSize = Mathf.Clamp(Screen.width / 49, 11, 32);
            float height = label.fontSize * 1.8f;
            int focus = target >= 0 ? target : hovered >= 0 && Lab.Remaining(hovered) > 0 ? hovered : Lab.Rock;
            int hits = Lab.Hits(focus);
            int mode = back ? 1 : target >= 0 ? 2 : Lab.Ghosting ? 3 : Escaped ? 4 :
                Lab.Remaining(focus) > 0 ? 5 : Lab.Broken ? 6 : 0;
            int key = mode + hits * 10;
            if (previous != key)
            {
                previous = key;
                status = mode switch
                {
                    1 => "Rewinding the room",
                    2 => "Rewinding one object",
                    3 => "Ghost",
                    4 => Settings.Win,
                    5 => $"Frozen    /    {hits} hits",
                    6 => Settings.Open,
                    _ => Settings.Goal
                };
            }
            GUI.Box(new Rect(0, 0, Screen.width, height), status, label);
            label.fontSize = Mathf.Clamp(Screen.width / 55, 10, 26);
            GUI.Box(new Rect(0, Screen.height - height, Screen.width, height), Settings.Guide, label);
        }
    }
}
