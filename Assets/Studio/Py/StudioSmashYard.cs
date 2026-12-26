using Py;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Studio.PyDemo
{
    [DisallowMultipleComponent]
    public sealed class StudioSmashYard : MonoBehaviour
    {
        public StudioSmashYardSettings Settings;
        public Camera View;
        public SmashSimulation Yard { get; private set; }
        public YardTool Selected { get; private set; }
        SmashYardView scene;
        float clock;
        GUIStyle label;
        bool replaying;

        void Start() => Begin();

        public void PlaceCamera()
        {
            if (!View || !Settings) return;
            View.transform.position = Settings.CameraPosition;
            View.transform.LookAt(Settings.LookAt);
            View.orthographic = true;
            View.orthographicSize = Settings.HalfHeight;
            View.clearFlags = CameraClearFlags.SolidColor;
            View.backgroundColor = Settings.Sky;
        }

        public void Begin()
        {
            if (Yard != null) return;
            if (!Settings || !View || !Settings.Paint)
            {
                Debug.LogError("Assign Yard Settings, Yard Paint and a camera to Smash Yard.", this);
                return;
            }
            PlaceCamera();
            Yard = new SmashSimulation(Settings.Physics);
            scene = new SmashYardView(transform, Settings, Yard);
            Yard.Impact += scene.Break;
            Selected = YardTool.Boulder;
            Repair();
        }

        public void Repair()
        {
            scene.ClearEffects();
            Yard.Reset();
            Restart(false);
        }

        public void Fire(YardTool tool, Vector3 point)
        {
            scene.ClearEffects();
            Yard.Throw(tool, ToPy(point));
            Restart(false);
        }

        public void Replay()
        {
            if (!Yard.CanReplay) return;
            scene.ClearEffects();
            Yard.Replay();
            Restart(true);
        }

        void Restart(bool repeat)
        {
            clock = 0f;
            replaying = repeat;
            View.transform.position = Settings.CameraPosition;
            scene.Draw();
        }

        public void Step(int ticks)
        {
            if (Yard == null) return;
            for (int i = 0; i < ticks; i++) Yard.Step();
            scene.Draw();
        }

        void Update()
        {
            if (Yard == null) return;
            ReadControls();
            float delta = Yard.World.FixedDelta;
            clock = Mathf.Min(clock + Time.deltaTime, delta * Settings.MaxSteps);
            int count = (int)(clock / delta);
            clock -= count * delta;
            if (count > 0) Step(count);
            scene.Animate(View, Time.deltaTime);
        }

        static InputAction Read(InputActionReference reference)
        {
            var action = reference ? reference.action : null;
            if (action != null && !action.enabled) action.Enable();
            return action;
        }

        void ReadControls()
        {
            var keyboard = Keyboard.current;
            if (keyboard != null)
            {
                if (keyboard[Settings.Boulder].wasPressedThisFrame) Selected = YardTool.Boulder;
                if (keyboard[Settings.Grenade].wasPressedThisFrame) Selected = YardTool.Grenade;
                if (keyboard[Settings.Arrow].wasPressedThisFrame) Selected = YardTool.Arrow;
                if (keyboard[Settings.Repair].wasPressedThisFrame) { Repair(); return; }
                if (keyboard[Settings.Replay].wasPressedThisFrame) { Replay(); return; }
            }
            var point = Read(Settings.Point);
            var press = Read(Settings.Press);
            var blast = Read(Settings.Blast);
            bool explode = blast != null && blast.WasPressedThisFrame();
            if (point == null || !(explode || press != null && press.WasPressedThisFrame())) return;
            var ray = View.ScreenPointToRay(point.ReadValue<Vector2>());
            Fire(explode ? YardTool.Blast : Selected, SmashYardView.Position(Yard.Aim(ToPy(ray.origin), ToPy(ray.direction))));
        }

        static V3 ToPy(Vector3 value) => new V3(value.x, value.y, value.z);

        void OnGUI()
        {
            if (Yard == null || !Settings.ShowControls) return;
            label ??= new GUIStyle(GUI.skin.box) { alignment = TextAnchor.MiddleCenter, richText = true };
            label.fontSize = Mathf.Clamp(Screen.width / 64, 10, 24);
            float height = label.fontSize * 1.8f;
            string tool = Selected == YardTool.Boulder ? "BOULDER" : Selected == YardTool.Grenade ? "GRENADE" : "ARROW";
            GUI.Box(new Rect(0, 0, Screen.width, height), "<b>SMASH YARD    /    <color=#FFCE52>" + tool +
                "</color></b>      " + (replaying ? "REPLAY" : "Click to fire"), label);
            GUI.Box(new Rect(0, Screen.height - height, Screen.width, height),
                "1  Boulder     2  Grenade     3  Arrow       Space  Blast       R  Repair       T  Replay", label);
        }

        void OnDestroy()
        {
            scene?.Dispose();
            Yard?.Dispose();
            Yard = null;
        }
    }
}
