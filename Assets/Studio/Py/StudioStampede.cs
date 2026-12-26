using Py;
using UnityEngine;
using UnityEngine.InputSystem;
using Stopwatch = System.Diagnostics.Stopwatch;

namespace Studio.PyDemo
{
    [DisallowMultipleComponent]
    public sealed class StudioStampede : MonoBehaviour
    {
        public StudioStampedeSettings Settings;
        public Camera View;
        public StampedeRun Run { get; private set; }
        public bool Rest { get; private set; }
        public double Milliseconds { get; private set; }
        public Vector3 Target { get; private set; }
        StampedePark park;
        InputAction point, press;
        bool jump, dragging, guided = true;
        Vector3 grip;
        float accumulator, elapsed;
        int requested;
        long samples;
        int steps;
        GUIStyle label;
        string controls;
        string status;

        void Start() => Begin();

        public void PlaceCamera()
        {
            if (!View || !Settings) return;
            View.orthographic = false;
            View.fieldOfView = 50;
            View.clearFlags = CameraClearFlags.SolidColor;
            View.backgroundColor = Settings.Sky;
            View.farClipPlane = 500;
            Frame(new Vector3(0,0,19),0);
        }

        void Frame(Vector3 truck, float fraction)
        {
            float zoom = Mathf.SmoothStep(0,1,fraction);
            var focus = truck + Vector3.back * Mathf.Lerp(3,36,zoom) + Vector3.up * (2.5f * (1 - zoom));
            View.transform.position = truck + Vector3.Lerp(Settings.Close,Settings.Wide,zoom);
            View.transform.LookAt(focus);
        }

        public void Begin()
        {
            if (Run != null) return;
            if (!Settings || !View || Settings.Problem() != null)
            {
                Debug.LogError(!Settings || !View ? "Assign Park Settings and a camera to Stampede." : Settings.Problem(), this);
                return;
            }
            PlaceCamera();
            controls = $"Drag the truck     {Settings.Jump}  Jump";
            point = Settings.Point?.action?.Clone();
            press = Settings.Press?.action?.Clone();
            point?.Enable();
            press?.Enable();
            SetCount(Settings.Park.Fans);
            park = new StampedePark(transform, Settings);
        }

        public void SetCount(int count)
        {
            requested = Mathf.Clamp(count,100,10000);
            if (Run == null && !isActiveAndEnabled) return;
            if (Run != null && Run.Count == requested) return;
            Run?.Dispose();
            Run = new StampedeRun(Settings.Park, requested);
            Target = new Vector3(0,0,19);
            elapsed = accumulator = 0;
            jump = dragging = false;
            guided = true;
            ResetMeter();
            Frame(Target,0);
        }

        void ResetMeter()
        {
            samples = steps = 0;
            Milliseconds = 0;
            status = null;
        }

        public void ToggleRest()
        {
            Rest = !Rest;
            ResetMeter();
        }

        public void Jump() => jump = true;

        public void Lead(Vector3 location)
        {
            guided = false;
            float x = Mathf.Clamp(location.x,-65,65);
            float z = Mathf.Clamp(location.z,-85,53);
            float height = Mathf.Abs(x) < 9 ? Settings.Park.Rise * Mathf.Clamp(1 + Mathf.Floor(z - StampedeRun.StairLine),0,StampedeRun.Steps) : 0;
            Target = new Vector3(x,height,z);
        }

        void Controls()
        {
            var keyboard = Keyboard.current;
            if (keyboard != null)
            {
                if (keyboard[Settings.Rest].wasPressedThisFrame) ToggleRest();
                if (keyboard[Settings.Jump].wasPressedThisFrame) Jump();
            }
            if (point == null || press == null) return;
            if (!press.IsPressed())
            {
                dragging = false;
                return;
            }
            var pixel = point.ReadValue<Vector2>();
            var ray = View.ScreenPointToRay(pixel);
            if (!new Plane(Vector3.up,Vector3.zero).Raycast(ray,out float distance)) return;
            var hit = ray.GetPoint(distance);
            if (press.WasPressedThisFrame() && pixel.y < Screen.height - 75 * PanelScale)
            {
                dragging = true;
                grip = Vector3.Distance(hit,Target) < 7 ? Target - hit : Vector3.zero;
            }
            if (dragging) Lead(hit + grip);
        }

        public void Step()
        {
            if (guided && elapsed < Settings.Pullback)
            {
                var end = Settings.Destination;
                Lead(Vector3.Lerp(new Vector3(0,0,19),new Vector3(end.x,0,end.y),elapsed / Settings.Pullback));
                guided = true;
            }
            long start = Stopwatch.GetTimestamp();
            Run.Step(new V3(Target.x,Target.y,Target.z),jump,Rest);
            samples += Stopwatch.GetTimestamp() - start;
            jump = false;
            if (++steps >= 15)
            {
                Milliseconds = 1000.0 * samples / (steps * Stopwatch.Frequency);
                samples = steps = 0;
                status = null;
            }
            elapsed += StampedeRun.Delta;
        }

        void Update()
        {
            if (Run == null) return;
            if (requested != Run.Count && !InputHeld()) SetCount(requested);
            Controls();
            accumulator = Mathf.Min(accumulator + Time.deltaTime,Settings.MaxSteps * StampedeRun.Delta);
            while (accumulator >= StampedeRun.Delta)
            {
                Step();
                accumulator -= StampedeRun.Delta;
            }
        }

        bool InputHeld() => press != null && press.IsPressed();

        void LateUpdate()
        {
            if (Run == null) return;
            if (!dragging) Frame(Target,elapsed / Settings.Pullback);
            park.Draw(Run,Target,View);
        }

        float PanelScale => Mathf.Clamp(Screen.width / 760f,0.8f,2);

        void OnGUI()
        {
            if (Run == null) return;
            float scale = PanelScale;
            var previous = GUI.matrix;
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale,scale,1));
            label ??= new GUIStyle(GUI.skin.label) { fontSize = 17, fontStyle = FontStyle.Bold };
            label.normal.textColor = Color.white;
            var old = GUI.color;
            GUI.color = Settings.Ink;
            GUI.DrawTexture(new Rect(10,10,530,65),Texture2D.whiteTexture);
            GUI.color = old;
            status ??= $"{Run.Count:N0} Pips     {Milliseconds:F2} ms / step     {Settings.Rest}  Rest far runners  {(Rest ? "ON" : "OFF")}";
            GUI.Label(new Rect(24,13,500,27),status,label);
            requested = Mathf.RoundToInt(GUI.HorizontalSlider(new Rect(24,49,205,20),requested,100,10000));
            GUI.Label(new Rect(248,40,290,27),controls,label);
            GUI.matrix = previous;
        }

        void OnDisable()
        {
            point?.Dispose();
            press?.Dispose();
            park?.Dispose();
            Run?.Dispose();
            park = null;
            Run = null;
        }

        void OnEnable()
        {
            if (didStart) Begin();
        }
    }
}
