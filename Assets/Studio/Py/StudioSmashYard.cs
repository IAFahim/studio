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
        InputAction point;
        InputAction press;
        InputAction blast;
        bool replaying;
        string heading;
        YardTool shownTool;
        bool showingReplay;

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
            point = Settings.Point?.action?.Clone();
            press = Settings.Press?.action?.Clone();
            blast = Settings.Blast?.action?.Clone();
            if (isActiveAndEnabled) EnableControls();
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

        void OnEnable()
        {
            if (Yard != null) EnableControls();
        }

        void EnableControls()
        {
            point?.Enable();
            press?.Enable();
            blast?.Enable();
        }

        void OnDisable()
        {
            point?.Disable();
            press?.Disable();
            blast?.Disable();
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
            bool explode = blast != null && blast.WasPressedThisFrame();
            if (point == null || !(explode || press != null && press.WasPressedThisFrame())) return;
            var ray = View.ScreenPointToRay(point.ReadValue<Vector2>());
            Fire(explode ? YardTool.Blast : Selected, SmashYardView.Position(Yard.Aim(ToPy(ray.origin), ToPy(ray.direction))));
        }

        static V3 ToPy(Vector3 value) => new V3(value.x, value.y, value.z);

        void OnGUI()
        {
            if (Yard == null || !Settings.ShowControls) return;
            label ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, richText = true };
            label.fontSize = Mathf.Clamp(Screen.width / 55, 10, 28);
            float height = label.fontSize * 1.8f;
            var shown = replaying ? Yard.LastTool : Selected;
            if (heading == null || shownTool != shown || showingReplay != replaying)
            {
                shownTool = shown;
                showingReplay = replaying;
                heading = "<b>SMASH YARD    /    <color=#FFCE52>" + shown.ToString().ToUpperInvariant() +
                    "</color></b>      " + (replaying ? "REPLAY" : "Click to fire");
            }
            var top = new Rect(0, 0, Screen.width, height);
            var bottom = new Rect(0, Screen.height - height, Screen.width, height);
            var previous = GUI.color;
            GUI.color = Settings.Steel;
            GUI.DrawTexture(top, Texture2D.whiteTexture);
            GUI.DrawTexture(bottom, Texture2D.whiteTexture);
            GUI.color = Color.white;
            label.normal.textColor = Color.white;
            GUI.Label(top, heading, label);
            GUI.Label(bottom,
                "<b>1</b> Boulder    <b>2</b> Grenade    <b>3</b> Arrow     <b>Space</b> Blast     <b>R</b> Repair     <b>T</b> Replay", label);
            GUI.color = previous;
        }

        void OnDestroy()
        {
            point?.Dispose();
            press?.Dispose();
            blast?.Dispose();
            scene?.Dispose();
            Yard?.Dispose();
            Yard = null;
        }
    }
}
