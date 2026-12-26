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
        InputAction launch, leftFlipper, rightFlipper, push, multiball;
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
            if (Settings.Launch?.action == null || Settings.Left?.action == null || Settings.Right?.action == null ||
                Settings.Nudge?.action == null || Settings.Multiball?.action == null)
            {
                Debug.LogError("Assign all five Pinball buttons in Pinball Settings or rebuild an older table with Studio > Rebuild Pinball.", this);
                return;
            }
            PlaceCamera();
            Table = new PinballSimulation(Settings.Rules);
            cabinet = new PinballView(transform, Settings, Table);
            if (isActiveAndEnabled) EnableButtons();
            cabinet.Draw();
        }

        void OnEnable()
        {
            if (Table != null) EnableButtons();
        }

        void EnableButtons()
        {
            launch = Settings.Launch.action.Clone();
            leftFlipper = Settings.Left.action.Clone();
            rightFlipper = Settings.Right.action.Clone();
            push = Settings.Nudge.action.Clone();
            multiball = Settings.Multiball.action.Clone();
            launch.Enable();
            leftFlipper.Enable();
            rightFlipper.Enable();
            push.Enable();
            multiball.Enable();
            controls.text = $"{Binding(launch)} launch    {Binding(leftFlipper)} / {Binding(rightFlipper)} flip    {Binding(push)} nudge    {Binding(multiball)} multiball";
        }

        static string Binding(InputAction action)
        {
            string names = "";
            foreach (var binding in action.bindings)
            {
                if (string.IsNullOrEmpty(binding.effectivePath)) continue;
                if (names.Length > 0) names += " or ";
                names += binding.ToDisplayString();
            }
            return names.Length == 0 ? "Unbound" : names;
        }

        void OnDisable()
        {
            launch?.Dispose();
            leftFlipper?.Dispose();
            rightFlipper?.Dispose();
            push?.Dispose();
            multiball?.Dispose();
            ClearPresses();
        }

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
            bool held = launch.IsPressed();
            bool left = leftFlipper.IsPressed();
            bool right = rightFlipper.IsPressed();
            tap |= launch.WasPressedThisFrame();
            leftTap |= leftFlipper.WasPressedThisFrame();
            rightTap |= rightFlipper.WasPressedThisFrame();
            nudge |= push.WasPressedThisFrame();
            multi |= multiball.WasPressedThisFrame();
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
