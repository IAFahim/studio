using UnityEngine;
using UnityEngine.InputSystem;

namespace Studio.PyDemo
{
    public sealed class StudioStuntDummies : MonoBehaviour
    {
        public StudioStuntDummiesSettings Settings;
        public Camera View;
        public StuntSimulation Show { get; private set; }
        public float Speed { get; private set; }
        public float Degrees { get; private set; }
        public int Volley { get; private set; }
        public bool Slow { get; private set; }
        StuntFairground fair;
        InputAction point;
        InputAction press;
        Vector2 start;
        bool aiming;
        float clock;
        GUIStyle label;
        string status;
        int shownScore = -1;

        public void PlaceCamera()
        {
            if (!View || !Settings) return;
            View.orthographic = true;
            View.transform.rotation = Quaternion.Euler(Settings.Pitch, 0, 0);
            View.transform.position = Settings.Focus - View.transform.forward * 40;
            View.orthographicSize = Settings.HalfWidth / Mathf.Min(View.aspect, 16f / 9);
            View.clearFlags = CameraClearFlags.SolidColor;
            View.backgroundColor = Settings.Sky;
        }

        void Start()
        {
            if (!Settings || !Settings.Paint || !View)
            {
                Debug.LogError("Assign Stunt Settings, Paint and a camera to Stunt Dummies.", this);
                return;
            }
            PlaceCamera();
            ResetRound();
            fair = new StuntFairground(transform, Settings, Show);
            fair.Draw(Show, Degrees);
            point = Settings.Point?.action?.Clone();
            press = Settings.Press?.action?.Clone();
            OnEnable();
        }

        void OnEnable()
        {
            point?.Enable();
            press?.Enable();
        }

        void OnDisable()
        {
            aiming = false;
            point?.Disable();
            press?.Disable();
        }

        void NewRound()
        {
            Show?.Dispose();
            Show = null;
            Show = new StuntSimulation(Settings.Physics);
            clock = 0;
            shownScore = -1;
        }

        public void ResetRound()
        {
            NewRound();
            Volley = 1;
            Speed = Settings.Physics.Speed;
            Degrees = Settings.Physics.Elevation;
            aiming = false;
            Slow = false;
            fair?.Draw(Show, Degrees);
        }

        public void Launch(int count)
        {
            float rate = Show.Rate;
            NewRound();
            Show.Rate = rate;
            Volley = count;
            Show.Fire(count, Degrees, Speed);
            fair.Draw(Show, Degrees);
        }

        public void Step(int ticks)
        {
            for (int i = 0; i < ticks; i++) Show.Step();
            fair.Draw(Show, Degrees);
        }

        void Update()
        {
            if (Show == null) return;
            View.orthographicSize = Settings.HalfWidth / Mathf.Min(View.aspect, 16f / 9);
            var keys = Keyboard.current;
            Slow = keys != null && keys[Settings.Slow].isPressed;
            if (keys != null)
            {
                if (keys[Settings.ResetRound].wasPressedThisFrame) ResetRound();
                int turn = (keys[Settings.Faster].wasPressedThisFrame ? 1 : 0) - (keys[Settings.Slower].wasPressedThisFrame ? 1 : 0);
                if (turn != 0)
                {
                    Show.Rate = Mathf.Clamp(Show.Rate + turn * Settings.TurnChange, Settings.TurnLimits.x, Settings.TurnLimits.y);
                    shownScore = -1;
                }
                for (int i = 0; i < Mathf.Min(5, Settings.Volley.Length); i++)
                    if (keys[Settings.Volley[i]].wasPressedThisFrame)
                    {
                        aiming = false;
                        Launch(i + 1);
                        break;
                    }
            }
            if (point != null && press != null)
                Aim(point.ReadValue<Vector2>(), press.WasPressedThisFrame(), press.WasReleasedThisFrame());
            float dt = Show.World.FixedDelta;
            clock = Mathf.Min(Settings.MaxSteps * dt, clock + Time.deltaTime * (Slow ? Settings.SlowMotion : 1));
            int ticks = (int)(clock / dt);
            clock -= ticks * dt;
            if (ticks > 0 || aiming) Step(ticks);
        }

        public void Aim(Vector2 pointer, bool down, bool up)
        {
            if (down)
            {
                var rookie = View.WorldToScreenPoint(StuntFairground.Point(Show.Target.pos));
                float radius = Settings.Physics.Height * Screen.height / (4 * View.orthographicSize);
                if (Mathf.Abs(pointer.x - rookie.x) < radius && Mathf.Abs(pointer.y - rookie.y) < radius * 1.2f)
                {
                    Show.Strike();
                    return;
                }
                aiming = true;
                start = pointer;
            }
            if (!aiming) return;
            var pull = (pointer - start) * (1080f / Screen.height);
            if (pull.sqrMagnitude > 16)
            {
                Degrees = Mathf.Clamp(Mathf.Atan2(pull.y, pull.x) * Mathf.Rad2Deg, Settings.AngleLimits.x, Settings.AngleLimits.y);
                Speed = Mathf.Lerp(Settings.SpeedLimits.x, Settings.SpeedLimits.y, pull.magnitude / Settings.DragPixelsAt1080);
                shownScore = -1;
            }
            if (!up) return;
            aiming = false;
            Launch(Volley);
        }

        void OnGUI()
        {
            if (Show == null) return;
            label ??= new GUIStyle(GUI.skin.box) { alignment = TextAnchor.MiddleCenter, richText = true };
            label.fontSize = Mathf.Clamp(Screen.width / 54, 10, 32);
            float bar = label.fontSize * 1.7f;
            if (shownScore != Show.Score)
            {
                shownScore = Show.Score;
                status = $"<b>STUNT DUMMIES     <color=#FFCF42>{shownScore:0000}</color></b>     Arm {Show.Hits}     Net {Show.Catches}     ×{Volley}     {Degrees:0}°   {Speed:0.0} m/s     {Show.Rate:0.00} rps";
            }
            GUI.Box(new Rect(0, 0, Screen.width, bar), status, label);
            label.fontSize = Mathf.Clamp(Screen.width / 63, 9, 28);
            GUI.Box(new Rect(0, Screen.height - bar, Screen.width, bar), Settings.Guide, label);
            var target = View.WorldToScreenPoint(StuntFairground.Point(Show.Target.pos));
            float width = label.fontSize * 5;
            GUI.Box(new Rect(target.x - width / 2, Screen.height - target.y - bar * 2.25f, width, bar), "ROOKIE", label);
            if (Slow) GUI.Box(new Rect(Screen.width / 2f - width, bar, width * 2, bar), "SLOW MOTION", label);
        }

        void OnDestroy()
        {
            point?.Dispose();
            press?.Dispose();
            fair?.Dispose();
            Show?.Dispose();
            Show = null;
        }
    }
}
