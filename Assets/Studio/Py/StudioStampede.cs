using Py;
using UnityEngine;
using UnityEngine.InputSystem;
using Stopwatch = System.Diagnostics.Stopwatch;

namespace Studio.PyDemo
{
    [DisallowMultipleComponent]
    public sealed class StudioStampede : MonoBehaviour
    {
        const int Fewest = 100, Most = 10000;

        internal readonly struct Hud
        {
            public readonly float Scale;
            public readonly Rect Panel, Status, Bar, Track, Caption;

            public Hud(float width)
            {
                Scale = Mathf.Clamp(width / 760f,0.8f,2);
                Panel = new Rect(10 * Scale,10 * Scale,530 * Scale,65 * Scale);
                Status = new Rect(24 * Scale,13 * Scale,500 * Scale,27 * Scale);
                Bar = new Rect(24 * Scale,50 * Scale,205 * Scale,10 * Scale);
                Track = new Rect(16 * Scale,42 * Scale,221 * Scale,26 * Scale);
                Caption = new Rect(248 * Scale,40 * Scale,290 * Scale,27 * Scale);
            }

            public int Count(float x) =>
                Mathf.RoundToInt(Mathf.Lerp(Fewest,Most,Mathf.InverseLerp(Bar.xMin,Bar.xMax,x)) / 100) * 100;

            public Rect Thumb(int count) =>
                new Rect(Mathf.Lerp(Bar.xMin,Bar.xMax,Mathf.InverseLerp(Fewest,Most,count)) - 5 * Scale,46 * Scale,10 * Scale,18 * Scale);
        }

        public StudioStampedeSettings Settings;
        public Camera View;
        public StampedeRun Run { get; private set; }
        bool Running => Run != null && !Run.Disposed;
        public bool Rest { get; private set; }
        public double Milliseconds { get; private set; }
        public Vector3 Target { get; private set; }
        StampedePark park;
        InputAction point, press, jumpButton, restButton;
        bool jump, dragging, sizing, guided;
        Vector3 grip, watch;
        float reach, zoom, accumulator, elapsed;
        int requested;
        long samples;
        int steps;
        bool stale;
        string restNames;
        GUIStyle label;
        readonly GUIContent status = new GUIContent();
        readonly GUIContent controls = new GUIContent();

        static Vector3 Parked => new Vector3(0,0,19);

        void Start() => Begin();

        void OnEnable()
        {
            if (didStart) Begin();
        }

        public void PlaceCamera()
        {
            if (!View || !Settings) return;
            View.orthographic = false;
            View.fieldOfView = 50;
            View.clearFlags = CameraClearFlags.SolidColor;
            View.backgroundColor = Settings.Sky;
            View.farClipPlane = 500;
            Frame(Parked,0);
        }

        void Frame(Vector3 truck, float fraction)
        {
            float wide = Mathf.SmoothStep(0,1,fraction);
            var focus = truck + Vector3.back * Mathf.Lerp(3,36,wide) + Vector3.up * (2.5f * (1 - wide));
            View.transform.position = truck + Vector3.Lerp(Settings.Close,Settings.Wide,wide);
            View.transform.LookAt(focus);
        }

        public void Begin()
        {
            if (Run != null || !isActiveAndEnabled) return;
            string problem = !Settings || !View ? "Assign Park Settings and a camera to Stampede." : Settings.Problem();
            if (problem != null)
            {
                Debug.LogError(problem,this);
                return;
            }
            useGUILayout = false;
            PlaceCamera();
            point = Settings.Point.action.Clone();
            press = Settings.Press.action.Clone();
            jumpButton = Settings.Jump.action.Clone();
            restButton = Settings.Rest.action.Clone();
            press.wantsInitialStateCheck = false;
            point.Enable();
            press.Enable();
            jumpButton.Enable();
            restButton.Enable();
            controls.text = $"Drag the truck     {Names(jumpButton)}  Jump";
            restNames = Names(restButton);
            park = new StampedePark(transform,Settings);
            requested = Settings.Park.Fans;
            Restart();
        }

        internal string ControlsLabel => controls.text;
        internal string RestLabel => restNames;

        internal static string Names(InputAction button)
        {
            string names = "";
            foreach (var binding in button.bindings)
            {
                if (binding.isComposite || string.IsNullOrEmpty(binding.effectivePath)) continue;
                string text = binding.ToDisplayString();
                if (string.IsNullOrEmpty(text)) continue;
                if (names.Length > 0) names += " or ";
                names += text;
            }
            return names.Length == 0 ? "Unbound" : names;
        }

        void OnDisable()
        {
            point?.Dispose();
            press?.Dispose();
            jumpButton?.Dispose();
            restButton?.Dispose();
            point = press = jumpButton = restButton = null;
            park?.Dispose();
            park = null;
            Run?.Dispose();
            Run = null;
            Rest = false;
        }

        public void SetCount(int count)
        {
            if (Run == null) return;
            requested = Mathf.Clamp(count,Fewest,Most);
            if (!Running || requested != Run.Count) Restart();
        }

        void Restart()
        {
            var next = new StampedeRun(Settings.Park,requested);
            Run?.Dispose();
            Run = next;
            Target = watch = Parked;
            elapsed = accumulator = zoom = 0;
            jump = dragging = sizing = false;
            guided = true;
            ResetMeter();
            Frame(Target,0);
        }

        void ResetMeter()
        {
            samples = steps = 0;
            Milliseconds = 0;
            stale = true;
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
            var hud = new Hud(Screen.width);
            var pixel = point.ReadValue<Vector2>();
            var cursor = new Vector2(pixel.x,Screen.height - pixel.y);
            if (press.WasPressedThisFrame())
            {
                sizing = hud.Track.Contains(cursor);
                dragging = !hud.Panel.Contains(cursor);
                if (dragging) Grab(View.ScreenPointToRay(pixel));
            }
            if (sizing)
            {
                stale |= requested != hud.Count(cursor.x);
                requested = hud.Count(cursor.x);
            }
            if (dragging)
            {
                var ray = View.ScreenPointToRay(pixel);
                if (new Plane(Vector3.up,Vector3.up * reach).Raycast(ray,out float distance)) Lead(ray.GetPoint(distance) + grip);
            }
            if (!press.IsPressed())
            {
                if (sizing) SetCount(requested);
                sizing = dragging = false;
            }
            if (restButton.WasPressedThisFrame()) ToggleRest();
            if (jumpButton.WasPressedThisFrame()) Jump();
        }

        void Grab(Ray ray)
        {
            var truck = new Bounds(Target + Vector3.up * 4,new Vector3(5,9,8));
            bool held = truck.IntersectRay(ray,out float distance);
            var hand = held ? ray.GetPoint(distance) : Vector3.zero;
            grip = held ? Target - hand : Vector3.zero;
            reach = hand.y;
        }

        public void Step()
        {
            if (!Running) return;
            if (guided && elapsed < Settings.Pullback)
            {
                var end = Settings.Destination;
                Lead(Vector3.Lerp(Parked,new Vector3(end.x,0,end.y),elapsed / Settings.Pullback));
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
                stale = true;
            }
            elapsed += StampedeRun.Delta;
        }

        void Update()
        {
            if (!Running) return;
            Controls();
            accumulator = Mathf.Min(accumulator + Time.deltaTime,Settings.MaxSteps * StampedeRun.Delta);
            while (accumulator >= StampedeRun.Delta)
            {
                Step();
                accumulator -= StampedeRun.Delta;
            }
        }

        void LateUpdate()
        {
            if (!Running) return;
            if (!dragging)
            {
                float ease = guided ? 1 : 1 - Mathf.Exp(-Time.deltaTime / Settings.CameraEase);
                watch = Vector3.Lerp(watch,Target,ease);
                zoom = Mathf.Lerp(zoom,Mathf.Clamp01(elapsed / Settings.Pullback),ease);
                Frame(watch,zoom);
            }
            park.Draw(Run,Target);
        }

        void OnGUI()
        {
            if (!Running || Event.current.type != EventType.Repaint) return;
            label ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleLeft, fontStyle = FontStyle.Bold, wordWrap = false };
            label.normal.textColor = Color.white;
            if (stale)
            {
                stale = false;
                status.text = $"{requested:N0} Pips     {Milliseconds:F2} ms / step     {restNames}  Rest far runners  {(Rest ? "ON" : "OFF")}";
            }
            var hud = new Hud(Screen.width);
            Fill(hud.Panel,Settings.Ink);
            Write(hud.Status,status,hud.Scale);
            Write(hud.Caption,controls,hud.Scale);
            var thumb = hud.Thumb(requested);
            var past = hud.Bar;
            past.xMax = thumb.center.x;
            Fill(hud.Bar,Settings.Sky);
            Fill(past,Settings.Lemon);
            Fill(thumb,Color.white);
        }

        void Write(Rect area, GUIContent text, float scale)
        {
            label.fontSize = Mathf.RoundToInt(17 * scale);
            float width = label.CalcSize(text).x;
            if (width > area.width) label.fontSize = Mathf.Max(1,Mathf.FloorToInt(label.fontSize * area.width / width));
            GUI.Label(area,text,label);
        }

        static void Fill(Rect area, Color color)
        {
            var previous = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(area,Texture2D.whiteTexture);
            GUI.color = previous;
        }
    }
}
