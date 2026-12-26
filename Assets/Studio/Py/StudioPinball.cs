using UnityEngine;
using UnityEngine.InputSystem;

namespace Studio.PyDemo
{
    [DisallowMultipleComponent]
    public sealed class StudioPinball : MonoBehaviour
    {
        public StudioPinballSettings Settings;
        public Camera View;
        public PinballSimulation Table { get; private set; }
        public int DisplayScore => Mathf.FloorToInt(score);
        PinballView cabinet;
        float remainder;
        float score;
        bool nudge;
        bool multi;
        bool tap;
        bool leftTap;
        bool rightTap;
        GUIStyle label;
        readonly GUIContent controls = new GUIContent();
        readonly GUIContent heading = new GUIContent();
        int lastScore = -1;
        int lastCount;
        int lastNudges;
        bool lastReady;

        void Start() => Begin();

        public void PlaceCamera()
        {
            View.transform.SetPositionAndRotation(new Vector3(0, 0, -12), Quaternion.identity);
            View.orthographic = true;
            View.clearFlags = CameraClearFlags.SolidColor;
            View.backgroundColor = Settings.Ink;
            Fit();
        }

        void Fit()
        {
            View.orthographicSize = Mathf.Max(5.2f, 4.55f / View.aspect);
        }

        public void Begin()
        {
            if (Table != null) return;
            if (!View || !Settings || !Settings.Paint || Settings.Rules == null)
            {
                Debug.LogError("Assign a camera, Pinball Settings and Pinball Paint before playing.", this);
                return;
            }
            PlaceCamera();
            Table = new PinballSimulation(Settings.Rules);
            cabinet = new PinballView(transform, Settings, Table);
            controls.text = $"{Settings.Launch} launch    {Settings.Left} / {Settings.Right} flip    {Settings.Nudge} nudge    {Settings.Multiball} multiball";
            cabinet.Draw();
        }

        void OnDisable() => ClearPresses();

        void ClearPresses()
        {
            nudge = multi = tap = leftTap = rightTap = false;
        }

        void Update()
        {
            if (Table == null) return;
            Fit();
            Advance(Time.deltaTime);
        }

        internal void Advance(float elapsed)
        {
            var keys = Keyboard.current;
            bool held = keys != null && keys[Settings.Launch].isPressed;
            bool left = keys != null && keys[Settings.Left].isPressed;
            bool right = keys != null && keys[Settings.Right].isPressed;
            if (keys != null)
            {
                tap |= keys[Settings.Launch].wasPressedThisFrame;
                leftTap |= keys[Settings.Left].wasPressedThisFrame;
                rightTap |= keys[Settings.Right].wasPressedThisFrame;
                nudge |= keys[Settings.Nudge].wasPressedThisFrame;
                multi |= keys[Settings.Multiball].wasPressedThisFrame;
            }
            float delta = Table.World.FixedDelta;
            remainder = Mathf.Min(remainder + elapsed, Settings.MaxSteps * delta);
            int ticks = (int)(remainder / delta);
            remainder -= ticks * delta;
            for (int i = 0; i < ticks; i++)
            {
                Table.Step(held || tap, left || leftTap, right || rightTap, nudge, multi);
                ClearPresses();
                score = Mathf.MoveTowards(score, Table.Score, Settings.PointsPerSecond * delta);
            }
            if (ticks > 0) cabinet.Draw();
        }

        void OnGUI()
        {
            if (Table == null || Event.current.type != EventType.Repaint) return;
            label ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            label.normal.textColor = Settings.Pearl;
            if (lastScore != DisplayScore || lastCount != Table.Count || lastNudges != Table.Nudges || lastReady != Table.Ready)
            {
                lastScore = DisplayScore;
                lastCount = Table.Count;
                lastNudges = Table.Nudges;
                lastReady = Table.Ready;
                string state = Table.Tilt ? "TILT" : Table.Ready ? "HOLD & RELEASE" :
                    Table.Count > 1 ? "MULTIBALL" : $"NUDGE   {Table.Nudges} / {Settings.Rules.TiltAt}";
                heading.text = $"PINBALL      {DisplayScore:D6}      {state}";
            }
            var previous = GUI.color;
            float strip = Screen.height * 0.085f;
            DrawStrip(0, strip, heading, Table.Tilt ? Settings.Pink : Settings.Violet);
            DrawStrip(Screen.height - strip, strip, controls, Settings.Field);
            GUI.color = previous;
        }

        void DrawStrip(float top, float height, GUIContent title, Color color)
        {
            var rect = new Rect(0, top, Screen.width, height);
            GUI.color = color;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = Color.white;
            label.fontSize = Mathf.Max(1, Mathf.FloorToInt(height * 0.62f));
            var size = label.CalcSize(title);
            float fit = Mathf.Min((rect.width - 12) / size.x, rect.height / size.y);
            if (fit < 1) label.fontSize = Mathf.Max(1, Mathf.FloorToInt(label.fontSize * fit));
            GUI.Label(rect, title, label);
        }

        void OnDestroy()
        {
            cabinet?.Dispose();
            Table?.Dispose();
            Table = null;
        }
    }
}
