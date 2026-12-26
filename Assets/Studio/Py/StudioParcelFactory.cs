using Py;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("Studio.Showcase.Tests")]

namespace Studio.PyDemo
{
    public sealed class StudioParcelFactory : MonoBehaviour
    {
        internal readonly struct Hud
        {
            public readonly Rect Header, Score, Caption, Bar, Footer;
            readonly float screenHeight;

            public Hud(float width, float height)
            {
                screenHeight = height;
                Header = new Rect(0, 0, width, height*.12f);
                Score = new Rect(0, 0, width*.53f, height*.12f);
                Caption = new Rect(width*.53f, 0, width*.13f, height*.12f);
                Bar = new Rect(width*.67f, height*.05f, width*.27f, height*.05f);
                Footer = new Rect(0, height*.92f, width, height*.08f);
            }

            public Rect HitArea => new Rect(Bar.x, screenHeight - Bar.yMax, Bar.width, Bar.height);

            public Rect Thumb(float fraction)
            {
                float halfWidth = Mathf.Min(4, Header.width*.005f);
                float inset = Mathf.Min(3, Bar.height*.25f);
                return new Rect(Bar.x + Bar.width*fraction - halfWidth, Bar.y - inset, 2*halfWidth, Bar.height + 2*inset);
            }
        }

        public StudioParcelFactorySettings Settings;
        public Camera View;
        public ParcelSimulation Line { get; private set; }
        public Vector2 Hopper => View.WorldToScreenPoint(new Vector3(-5.4f, 1.6f, 0));
        public Rect Slider => new Hud(Screen.width, Screen.height).HitArea;
        ParcelWorkshop workshop;
        InputAction point, click, exchange;
        float clock;
        bool adjusting;
        GUIStyle label;
        string score;
        int lastRight, lastWrong;
        bool lastSwap;

        public void PlaceCamera()
        {
            View.transform.position = Settings.CameraPosition;
            View.transform.LookAt(Settings.Focus);
            View.orthographic = true;
            Fit(View);
            View.clearFlags = CameraClearFlags.SolidColor;
            View.backgroundColor = Settings.Sky;
        }

        void Fit(Camera camera)
        {
            if (camera == View) camera.orthographicSize = Mathf.Max(Settings.HalfHeight, 6.35f/camera.aspect);
        }

        void BeginCamera(ScriptableRenderContext context, Camera camera) => Fit(camera);

        void OnEnable()
        {
            if (!Settings || !View || !Settings.Paint)
            {
                Debug.LogError("Assign factory settings, paint and camera before starting the line.", this);
                return;
            }
            PlaceCamera();
            RenderPipelineManager.beginCameraRendering += BeginCamera;
            Line = new ParcelSimulation(Settings.Rules);
            workshop = new ParcelWorkshop(transform, Settings);
            point = Settings.Point?.action?.Clone();
            click = Settings.Click?.action?.Clone();
            exchange = Settings.Exchange?.action?.Clone();
            point?.Enable();
            click?.Enable();
            exchange?.Enable();
            workshop.Draw(Line);
        }

        void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= BeginCamera;
            point?.Disable();
            click?.Disable();
            exchange?.Disable();
            point?.Dispose();
            click?.Dispose();
            exchange?.Dispose();
            point = click = exchange = null;
            workshop?.Dispose();
            workshop = null;
            Line?.Dispose();
            Line = null;
            score = null;
            clock = 0;
            adjusting = false;
        }

        public Vector2 ScreenPoint(int id) => View.WorldToScreenPoint(ParcelWorkshop.Position(Line.At(id).pos));

        void Update()
        {
            if (Line == null) return;
            if (exchange != null && exchange.WasPressedThisFrame()) Line.Swap = !Line.Swap;
            if (point != null && click != null) Pointer(point.ReadValue<Vector2>());
            clock += Time.deltaTime;
            while (clock >= Line.World.FixedDelta)
            {
                clock -= Line.World.FixedDelta;
                Line.Step();
            }
            workshop.Draw(Line);
        }

        void Pointer(Vector2 mouse)
        {
            float metre = View.pixelHeight / (2 * View.orthographicSize);
            if (click.WasPressedThisFrame())
            {
                adjusting = Slider.Contains(mouse);
                if (!adjusting)
                {
                    float nearest = .55f*metre;
                    int picked = -1;
                    for (int i = 0; i < Line.Boxes.Count; i++)
                    {
                        int id = Line.Boxes[i];
                        float distance = Vector2.Distance(mouse, ScreenPoint(id));
                        if (distance >= nearest) continue;
                        nearest = distance;
                        picked = id;
                    }
                    if (picked >= 0) Line.Grab(picked);
                    else if (Vector2.Distance(mouse, Hopper) < .85f*metre) Line.Drop();
                }
            }
            if (!click.IsPressed())
            {
                adjusting = false;
                Line.Release();
            }
            else if (adjusting)
            {
                var slider = Slider;
                float fraction = Mathf.InverseLerp(slider.xMin, slider.xMax, mouse.x);
                Line.Speed = Mathf.Lerp(Settings.Rules.Speed, Settings.Rules.MaxSpeed, fraction);
            }
            else if (Line.Holding)
            {
                var ray = View.ScreenPointToRay(mouse);
                var floor = new Plane(Vector3.up, Vector3.zero);
                if (!floor.Raycast(ray, out var distance)) return;
                var target = ray.GetPoint(distance);
                Line.Drag(new V3(Mathf.Clamp(target.x, -6, 4), Settings.CarryHeight, Mathf.Clamp(target.z, -1, 3.5f)));
            }
        }

        void OnGUI()
        {
            if (Line == null) return;
            label ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            label.fontSize = Mathf.Clamp(Screen.width/45, 12, 26);
            if (score == null || lastRight != Line.Right || lastWrong != Line.Wrong || lastSwap != Line.Swap)
            {
                lastRight = Line.Right;
                lastWrong = Line.Wrong;
                lastSwap = Line.Swap;
                score = $"SORTED  {lastRight}     MISSED  {lastWrong}       E   /   {(lastSwap ? "BLUE" : "RED")} TO SLIDE";
            }
            var hud = new Hud(Screen.width, Screen.height);
            Fill(hud.Header, Settings.Ink);
            label.normal.textColor = Settings.Cream;
            GUI.Label(hud.Score, score, label);
            GUI.Label(hud.Caption, "SPEED", label);
            var bar = hud.Bar;
            Fill(bar, Settings.Cream);
            float fraction = Mathf.InverseLerp(Settings.Rules.Speed, Settings.Rules.MaxSpeed, Line.Speed);
            bar.width *= fraction;
            Fill(bar, Settings.Gold);
            Fill(hud.Thumb(fraction), Settings.Mint);
            Fill(hud.Footer, Settings.Ink);
            GUI.Label(hud.Footer, "Click the hopper to feed    /    Drag a box to lift it    /    E swaps the flap", label);
        }

        static void Fill(Rect area, Color colour)
        {
            var previous = GUI.color;
            GUI.color = colour;
            GUI.DrawTexture(area, Texture2D.whiteTexture);
            GUI.color = previous;
        }
    }
}
